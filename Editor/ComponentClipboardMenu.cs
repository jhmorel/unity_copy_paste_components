using System;
using UnityEditor;
using UnityEngine;

namespace CopyPasteComponents
{
    /// <summary>
    /// Adds "Copy/Paste Component Data" to every component's context menu in the Inspector,
    /// plus a top-level Tools menu for quick keyboard access.
    ///
    /// NOTE: shortcuts (%#C / %#B) are only declared on the Tools menu entries.
    /// Declaring the same shortcut on CONTEXT/Component/ causes Unity to resolve
    /// the key binding with Transform as context, so the context menu entries
    /// are shortcut-free and must be triggered by right-clicking the component.
    /// </summary>
    public static class ComponentClipboardMenu
    {
        // ─── Inspector context menu: Copy ─────────────────────────────────────────

        [MenuItem("CONTEXT/Component/Copy Component Data (Cross-Instance)", false, 499)]
        static void CopyComponent(MenuCommand cmd)
        {
            var component = cmd.context as Component;
            if (component == null) return;
            ClipboardCore.CopyComponent(component);
        }

        [MenuItem("CONTEXT/Component/Copy Component Data (Cross-Instance)", true)]
        static bool CopyComponentValidate(MenuCommand cmd) => cmd.context is Component;

        // ─── Inspector context menu: Paste ────────────────────────────────────────

        [MenuItem("CONTEXT/Component/Paste Component Data (Cross-Instance)", false, 500)]
        static void PasteComponent(MenuCommand cmd)
        {
            var component = cmd.context as Component;
            if (component == null) return;

            // Smart paste: if the right-clicked component's type doesn't match the
            // clipboard type, look for a matching component on the same GameObject.
            component = ResolveTarget(component);

            Undo.RecordObject(component, "Paste Component Data");
            var result = ClipboardCore.PasteToComponent(component);
            if (!result.Success)
                EditorUtility.DisplayDialog("Paste Failed", result.Message, "OK");
            else
                EditorUtility.SetDirty(component);
        }

        [MenuItem("CONTEXT/Component/Paste Component Data (Cross-Instance)", true)]
        static bool PasteComponentValidate(MenuCommand cmd)
            => cmd.context is Component && ClipboardCore.HasClipboard();

        // ─── Inspector context menu: Paste as New ─────────────────────────────────

        [MenuItem("CONTEXT/Component/Paste as New Component (Cross-Instance)", false, 501)]
        static void PasteAsNewComponent(MenuCommand cmd)
        {
            var component = cmd.context as Component;
            if (component == null) return;

            var result = ClipboardCore.AddComponentFromClipboard(component.gameObject);
            if (!result.Success)
                EditorUtility.DisplayDialog("Paste as New Component", result.Message, "OK");
        }

        [MenuItem("CONTEXT/Component/Paste as New Component (Cross-Instance)", true)]
        static bool PasteAsNewComponentValidate(MenuCommand cmd)
            => cmd.context is Component && ClipboardCore.HasClipboard();

        // ─── Tools menu (with shortcuts) ──────────────────────────────────────────

        [MenuItem("Tools/Component Clipboard/Copy Selected Component  %#C", false, 10)]
        static void ToolsCopySelected()
        {
            var component = GetFocusedComponent();
            if (component == null)
            {
                EditorUtility.DisplayDialog("Copy Component Data",
                    "Select a GameObject and focus a component in the Inspector first.", "OK");
                return;
            }
            ClipboardCore.CopyComponent(component);
        }

        [MenuItem("Tools/Component Clipboard/Paste to Selected Component  %#B", false, 11)]
        static void ToolsPasteSelected()
        {
            if (Selection.activeGameObject == null)
            {
                EditorUtility.DisplayDialog("Paste Component Data",
                    "Select a GameObject in the Hierarchy first.", "OK");
                return;
            }

            // Try to paste to the best matching component on the selected GO.
            var target = FindMatchingComponentOnGO(Selection.activeGameObject);
            if (target == null)
            {
                EditorUtility.DisplayDialog("Paste Component Data",
                    "No suitable component found on the selected GameObject.\n" +
                    "Right-click the specific component in the Inspector to force-paste.", "OK");
                return;
            }

            Undo.RecordObject(target, "Paste Component Data");
            var result = ClipboardCore.PasteToComponent(target);
            if (!result.Success)
                EditorUtility.DisplayDialog("Paste Failed", result.Message, "OK");
            else
                EditorUtility.SetDirty(target);
        }

        [MenuItem("Tools/Component Clipboard/Paste to Selected Component  %#B", true)]
        static bool ToolsPasteSelectedValidate() => ClipboardCore.HasClipboard();

        [MenuItem("Tools/Component Clipboard/Paste as New Component  %#N", false, 12)]
        static void ToolsPasteAsNew()
        {
            if (Selection.activeGameObject == null)
            {
                EditorUtility.DisplayDialog("Paste as New Component",
                    "Select a GameObject in the Hierarchy first.", "OK");
                return;
            }
            var result = ClipboardCore.AddComponentFromClipboard(Selection.activeGameObject);
            if (!result.Success)
                EditorUtility.DisplayDialog("Paste as New Component", result.Message, "OK");
        }

        [MenuItem("Tools/Component Clipboard/Paste as New Component  %#N", true)]
        static bool ToolsPasteAsNewValidate() => ClipboardCore.HasClipboard();

        // ─── Smart target resolution ──────────────────────────────────────────────

        /// <summary>
        /// If the right-clicked component matches the clipboard type, return it as-is.
        /// Otherwise look for a same-type component on the same GameObject.
        /// Falls back to the original component if nothing better is found.
        /// </summary>
        static Component ResolveTarget(Component clicked)
        {
            var payload = ClipboardCore.LoadPayload();
            if (payload == null) return clicked;

            // Exact type name match — use the clicked component directly.
            if (clicked.GetType().Name == payload.shortTypeName) return clicked;

            // Search siblings for a better match.
            var match = FindMatchingComponentOnGO(clicked.gameObject, payload.shortTypeName);
            if (match != null)
            {
                Debug.Log($"[CopyPasteComponents] Redirecting paste from {clicked.GetType().Name} → {match.GetType().Name}");
                return match;
            }

            // No match: paste to whatever was right-clicked (Lenient mode may still apply values).
            return clicked;
        }

        /// <summary>
        /// Find the first component on a GO whose type name matches the clipboard's shortTypeName.
        /// Falls back to the first non-Transform component if no exact match exists.
        /// </summary>
        static Component FindMatchingComponentOnGO(GameObject go, string shortTypeName = null)
        {
            if (shortTypeName == null)
            {
                var payload = ClipboardCore.LoadPayload();
                shortTypeName = payload?.shortTypeName;
            }

            Component fallback = null;
            foreach (var c in go.GetComponents<Component>())
            {
                if (c is Transform) continue;
                if (c.GetType().Name == shortTypeName) return c;
                if (fallback == null) fallback = c;
            }

            // Also try partial / full qualified name match.
            if (shortTypeName != null)
            {
                foreach (var c in go.GetComponents<Component>())
                {
                    if (c is Transform) continue;
                    if (c.GetType().FullName?.EndsWith(shortTypeName, StringComparison.OrdinalIgnoreCase) == true)
                        return c;
                }
            }

            return fallback;
        }

        // ─── Focus helper for Tools menu ──────────────────────────────────────────

        /// <summary>
        /// Returns the most relevant component for the current inspector focus.
        /// Prefers a component whose type matches the clipboard, then any non-Transform component.
        /// </summary>
        static Component GetFocusedComponent()
        {
            if (Selection.activeGameObject == null) return null;

            var payload = ClipboardCore.LoadPayload();
            string clipType = payload?.shortTypeName;

            Component fallback = null;
            foreach (var ed in ActiveEditorTracker.sharedTracker.activeEditors)
            {
                if (ed.target is Component c && !(c is Transform))
                {
                    if (clipType != null && c.GetType().Name == clipType) return c;
                    if (fallback == null) fallback = c;
                }
            }
            return fallback;
        }
    }
}
