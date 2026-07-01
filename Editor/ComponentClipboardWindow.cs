using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace CopyPasteComponents
{
    public class ComponentClipboardWindow : EditorWindow
    {
        // ─── State ────────────────────────────────────────────────────────────────

        ClipboardPayload    _payload;
        ClipboardHistory    _history;
        PasteResult         _lastResult;

        Vector2             _propScroll;
        Vector2             _histScroll;
        bool                _showProperties;
        bool                _showSettings;
        bool                _showHistory;
        string              _filterText = "";

        static readonly Color ColorOk    = new Color(0.4f, 0.85f, 0.4f);
        static readonly Color ColorWarn  = new Color(0.95f, 0.75f, 0.2f);
        static readonly Color ColorErr   = new Color(0.95f, 0.4f, 0.35f);
        static readonly Color ColorPanel = new Color(0.18f, 0.18f, 0.18f, 0.5f);

        // ─── Lifecycle ────────────────────────────────────────────────────────────

        [MenuItem("Tools/Component Clipboard/Open Window  %#V", priority = 1)]
        public static void ShowWindow()
        {
            var win = GetWindow<ComponentClipboardWindow>();
            win.titleContent = new GUIContent("Component Clipboard", EditorGUIUtility.FindTexture("d_Clipboard"));
            win.minSize = new Vector2(320, 420);
            win.Show();
        }

        void OnEnable()
        {
            ClipboardCore.OnClipboardChanged += RefreshPayload;
            RefreshPayload();
        }

        void OnDisable()
        {
            ClipboardCore.OnClipboardChanged -= RefreshPayload;
        }

        void RefreshPayload()
        {
            _payload = ClipboardCore.LoadPayload();
            _history = ClipboardCore.LoadHistory();
            Repaint();
        }

        // ─── GUI ──────────────────────────────────────────────────────────────────

        void OnGUI()
        {
            DrawHeader();
            DrawClipboardPanel();
            DrawPasteButton();
            DrawLastResult();
            DrawHistoryPanel();
            DrawSettingsPanel();
            DrawFooter();
        }

        // ─── Header ───────────────────────────────────────────────────────────────

        void DrawHeader()
        {
            EditorGUILayout.Space(4);
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label("Component Clipboard", EditorStyles.boldLabel);
                GUILayout.FlexibleSpace();

                Color watcherColor = SharedClipboardWatcher.IsActive ? ColorOk : ColorErr;
                string watcherLabel = SharedClipboardWatcher.IsActive ? "● Live" : "○ Off";
                GUI.contentColor = watcherColor;
                GUILayout.Label(watcherLabel, EditorStyles.miniLabel);
                GUI.contentColor = Color.white;

                if (!SharedClipboardWatcher.IsActive && GUILayout.Button("Reconnect", EditorStyles.miniButton))
                    SharedClipboardWatcher.Restart();
            }
            DrawSeparator();
        }

        // ─── Clipboard panel ──────────────────────────────────────────────────────

        void DrawClipboardPanel()
        {
            if (_payload == null)
            {
                DrawBox(() =>
                {
                    GUI.contentColor = new Color(0.6f, 0.6f, 0.6f);
                    GUILayout.Label("Clipboard is empty.\nRight-click a component → Copy Component Data.", EditorStyles.wordWrappedMiniLabel);
                    GUI.contentColor = Color.white;
                });
                return;
            }

            DrawBox(() =>
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Label(_payload.shortTypeName, EditorStyles.boldLabel);
                    GUILayout.FlexibleSpace();
                    GUILayout.Label($"{_payload.properties.Count} props", EditorStyles.miniLabel);
                }

                if (!string.IsNullOrEmpty(_payload.sourceGameObject))
                    GUILayout.Label($"from: {_payload.sourceGameObject}", EditorStyles.miniLabel);

                if (!string.IsNullOrEmpty(_payload.unityVersion))
                    GUILayout.Label($"Unity {_payload.unityVersion}  ·  {FormatTime(_payload.capturedAt)}", EditorStyles.miniLabel);

                // Property list (collapsible)
                _showProperties = EditorGUILayout.Foldout(_showProperties, "Properties", true);
                if (_showProperties)
                {
                    _filterText = EditorGUILayout.TextField(_filterText, EditorStyles.toolbarSearchField);

                    _propScroll = EditorGUILayout.BeginScrollView(_propScroll, GUILayout.MaxHeight(160));
                    foreach (var entry in _payload.properties)
                    {
                        if (!string.IsNullOrEmpty(_filterText) &&
                            entry.path.IndexOf(_filterText, StringComparison.OrdinalIgnoreCase) < 0)
                            continue;

                        using (new EditorGUILayout.HorizontalScope())
                        {
                            GUI.contentColor = new Color(0.75f, 0.9f, 1f);
                            GUILayout.Label(entry.path, EditorStyles.miniLabel, GUILayout.MaxWidth(180));
                            GUI.contentColor = Color.white;
                            string preview = entry.value?.Length > 32 ? entry.value.Substring(0, 32) + "…" : entry.value;
                            GUILayout.Label(preview, EditorStyles.miniLabel);
                        }
                    }
                    EditorGUILayout.EndScrollView();
                }
            });
        }

        // ─── Paste buttons ────────────────────────────────────────────────────────

        void DrawPasteButton()
        {
            if (_payload == null) return;

            EditorGUILayout.Space(4);
            Component target   = GetSelectedComponent();
            GameObject targetGO = Selection.activeGameObject;

            // ── Paste Component Values ────────────────────────────────────────────
            using (new EditorGUI.DisabledScope(target == null))
            {
                string label = target != null
                    ? $"Paste Values → {target.GetType().Name}"
                    : "Select a component in the Inspector";

                if (GUILayout.Button(label, GUILayout.Height(26)))
                {
                    Undo.RecordObject(target, "Paste Component Data");
                    _lastResult = ClipboardCore.PasteToComponent(target);
                    EditorUtility.SetDirty(target);
                }
            }

            // ── Paste as New Component ────────────────────────────────────────────
            using (new EditorGUI.DisabledScope(targetGO == null))
            {
                bool typeKnown = ClipboardCore.FindComponentType(_payload) != null;
                string newLabel = targetGO != null
                    ? (typeKnown
                        ? $"Paste as New  →  {_payload.shortTypeName} on {targetGO.name}"
                        : $"Paste as New  —  '{_payload.shortTypeName}' not found in project")
                    : "Select a GameObject in the Hierarchy";

                Color prev = GUI.backgroundColor;
                GUI.backgroundColor = typeKnown ? new Color(0.35f, 0.6f, 1f) : new Color(0.5f, 0.5f, 0.5f);

                using (new EditorGUI.DisabledScope(!typeKnown || targetGO == null))
                {
                    if (GUILayout.Button(newLabel, GUILayout.Height(26)))
                    {
                        _lastResult = ClipboardCore.AddComponentFromClipboard(targetGO);
                    }
                }
                GUI.backgroundColor = prev;
            }

            EditorGUILayout.Space(4);
        }

        // ─── Last result feedback ─────────────────────────────────────────────────

        void DrawLastResult()
        {
            if (_lastResult == null) return;
            Color c = _lastResult.Success ? (_lastResult.Skipped > 0 ? ColorWarn : ColorOk) : ColorErr;
            DrawBox(() =>
            {
                GUI.contentColor = c;
                GUILayout.Label(_lastResult.Message, EditorStyles.wordWrappedMiniLabel);
                GUI.contentColor = Color.white;
            });
        }

        // ─── History panel ────────────────────────────────────────────────────────

        void DrawHistoryPanel()
        {
            DrawSeparator();
            using (new EditorGUILayout.HorizontalScope())
            {
                _showHistory = EditorGUILayout.Foldout(_showHistory, $"History ({_history?.entries.Count ?? 0})", true);
                GUILayout.FlexibleSpace();
                using (new EditorGUI.DisabledScope(_history == null || _history.entries.Count == 0))
                {
                    if (GUILayout.Button("Clear", EditorStyles.miniButton, GUILayout.Width(42)))
                    {
                        ClipboardCore.ClearHistory();
                        _history = new ClipboardHistory();
                    }
                }
            }
            if (!_showHistory || _history == null || _history.entries.Count == 0) return;

            Component target   = GetSelectedComponent();
            GameObject targetGO = Selection.activeGameObject;
            _histScroll = EditorGUILayout.BeginScrollView(_histScroll, GUILayout.MaxHeight(140));
            for (int i = 0; i < _history.entries.Count; i++)
            {
                var entry = _history.entries[i];
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Label(entry.shortTypeName, EditorStyles.miniLabel, GUILayout.Width(120));
                    GUILayout.Label(FormatTime(entry.capturedAt), EditorStyles.miniLabel);
                    GUILayout.FlexibleSpace();

                    // Paste Values
                    using (new EditorGUI.DisabledScope(target == null))
                    {
                        if (GUILayout.Button("Values", EditorStyles.miniButton, GUILayout.Width(46)))
                        {
                            Undo.RecordObject(target, "Paste Component Data (History)");
                            _lastResult = ClipboardCore.PasteFromHistory(target, i);
                            EditorUtility.SetDirty(target);
                        }
                    }

                    // Paste as New
                    using (new EditorGUI.DisabledScope(targetGO == null))
                    {
                        if (GUILayout.Button("+New", EditorStyles.miniButton, GUILayout.Width(38)))
                        {
                            RestoreFromHistory(i);
                            _lastResult = ClipboardCore.AddComponentFromClipboard(targetGO);
                        }
                    }

                    // Restore to clipboard
                    if (GUILayout.Button("↑", EditorStyles.miniButton, GUILayout.Width(22)))
                        RestoreFromHistory(i);
                }
            }
            EditorGUILayout.EndScrollView();
        }

        // ─── Settings panel ───────────────────────────────────────────────────────

        void DrawSettingsPanel()
        {
            DrawSeparator();
            _showSettings = EditorGUILayout.Foldout(_showSettings, "Settings", true);
            if (!_showSettings) return;

            EditorGUI.indentLevel++;
            ClipboardCore.PasteMode = (PasteMode)EditorGUILayout.EnumPopup("Paste Mode", ClipboardCore.PasteMode);

            EditorGUILayout.LabelField("Clipboard file:", EditorStyles.miniLabel);
            using (new EditorGUI.DisabledScope(true))
                EditorGUILayout.TextField(ClipboardCore.ClipboardFile);

            if (GUILayout.Button("Open folder", EditorStyles.miniButton))
                EditorUtility.RevealInFinder(ClipboardCore.ClipboardFile);

            EditorGUI.indentLevel--;
        }

        // ─── Utilities ────────────────────────────────────────────────────────────

        static Component GetSelectedComponent()
        {
            // Returns the first active editor that is inspecting a Component
            if (Selection.activeGameObject == null) return null;
            var editors = ActiveEditorTracker.sharedTracker.activeEditors;
            foreach (var ed in editors)
            {
                if (ed.target is Component c && !(c is Transform)) return c;
            }
            return null;
        }

        void RestoreFromHistory(int index)
        {
            if (_history == null || index >= _history.entries.Count) return;
            var entry = _history.entries[index];
            System.IO.File.WriteAllText(ClipboardCore.ClipboardFile, entry.payloadJson, System.Text.Encoding.UTF8);
            ClipboardCore.RaiseClipboardChanged();
        }

        static string FormatTime(string iso)
        {
            if (DateTime.TryParse(iso, null, System.Globalization.DateTimeStyles.RoundtripKind, out DateTime dt))
            {
                var local = dt.ToLocalTime();
                return DateTime.Now.Date == local.Date ? local.ToString("HH:mm:ss") : local.ToString("MM/dd HH:mm");
            }
            return iso;
        }

        static void DrawSeparator()
        {
            EditorGUILayout.Space(2);
            Rect r = EditorGUILayout.GetControlRect(false, 1);
            EditorGUI.DrawRect(r, new Color(0.1f, 0.1f, 0.1f, 0.5f));
            EditorGUILayout.Space(2);
        }

        static void DrawBox(Action content)
        {
            using var scope = new EditorGUILayout.VerticalScope(EditorStyles.helpBox);
            content();
        }

        // ─── Footer ───────────────────────────────────────────────────────────────

        static GUIStyle  _imgBtnStyle;
        static Texture2D _texWeb;
        static Texture2D _texIg;
        static Texture2D _texKofi;

        void LoadFooterTextures()
        {
            if (_texWeb   == null) _texWeb   = LoadTex("web_button");
            if (_texIg    == null) _texIg    = LoadTex("ig_button");
            if (_texKofi  == null) _texKofi  = LoadTex("kofi_button");
            if (_imgBtnStyle == null)
                _imgBtnStyle = new GUIStyle(GUIStyle.none) { alignment = TextAnchor.MiddleCenter };
        }

        static Texture2D LoadTex(string name)
        {
            string[] guids = AssetDatabase.FindAssets(name);
            return guids.Length > 0
                ? AssetDatabase.LoadAssetAtPath<Texture2D>(AssetDatabase.GUIDToAssetPath(guids[0]))
                : null;
        }

        void DrawFooter()
        {
            GUILayout.FlexibleSpace();
            DrawSeparator();
            LoadFooterTextures();

            const float btnH = 28f;

            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.FlexibleSpace();
                DrawImgButton(_texWeb,  "jhmorel.com", "https://www.jhmorel.com",             btnH);
                GUILayout.Space(6);
                DrawImgButton(_texIg,   "@jh_morel",   "https://www.instagram.com/jh_morel/", btnH);
                GUILayout.Space(6);
                DrawImgButton(_texKofi, "Ko-fi",       "https://ko-fi.com/jhmorel",           btnH);
                GUILayout.FlexibleSpace();
            }

            EditorGUILayout.Space(4);
        }

        void DrawImgButton(Texture2D tex, string fallback, string url, float h)
        {
            if (tex != null)
            {
                float w = h * ((float)tex.width / tex.height);
                if (GUILayout.Button(tex, _imgBtnStyle, GUILayout.Width(w), GUILayout.Height(h)))
                    Application.OpenURL(url);
            }
            else
            {
                if (GUILayout.Button(fallback, EditorStyles.miniButton, GUILayout.Height(h)))
                    Application.OpenURL(url);
            }
            EditorGUIUtility.AddCursorRect(GUILayoutUtility.GetLastRect(), MouseCursor.Link);
        }
    }
}
