using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace CopyPasteComponents
{
    /// <summary>
    /// Core logic for copying and pasting component data.
    /// Reads/writes a shared JSON file so all Unity instances share the same clipboard.
    /// </summary>
    public static class ClipboardCore
    {
        // ─── Public settings ──────────────────────────────────────────────────────

        public static PasteMode PasteMode = PasteMode.Lenient;

        // ─── Paths ────────────────────────────────────────────────────────────────

        static string ClipboardDir  => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "UnityComponentClipboard");

        public static string ClipboardFile  => Path.Combine(ClipboardDir, "clipboard.json");
        public static string HistoryFile    => Path.Combine(ClipboardDir, "history.json");

        const int MaxHistory = 10;

        // ─── Events ───────────────────────────────────────────────────────────────

        public static event Action OnClipboardChanged;

        internal static void RaiseClipboardChanged() => OnClipboardChanged?.Invoke();

        // ─── Copy ─────────────────────────────────────────────────────────────────

        public static bool CopyComponent(Component component)
        {
            if (component == null) return false;

            var payload = new ClipboardPayload
            {
                componentTypeName  = component.GetType().AssemblyQualifiedName,
                shortTypeName      = component.GetType().Name,
                unityVersion       = Application.unityVersion,
                capturedAt         = DateTime.UtcNow.ToString("o"),
                sourceGameObject   = component.gameObject.name,
            };

            var so = new SerializedObject(component);
            so.Update();
            CollectProperties(so, payload.properties);

            string json = JsonUtility.ToJson(payload, prettyPrint: true);
            EnsureDir();
            File.WriteAllText(ClipboardFile, json, System.Text.Encoding.UTF8);

            AppendHistory(payload.shortTypeName, payload.capturedAt, json);
            RaiseClipboardChanged();

            Debug.Log($"[CopyPasteComponents] Copied <b>{payload.shortTypeName}</b> — {payload.properties.Count} properties");
            return true;
        }

        // ─── Paste ────────────────────────────────────────────────────────────────

        public static PasteResult PasteToComponent(Component component)
        {
            if (component == null) return PasteResult.Fail("Target component is null.");

            ClipboardPayload payload = LoadPayload();
            if (payload == null) return PasteResult.Fail("Clipboard is empty.");

            var so = new SerializedObject(component);
            so.Update();

            var lookup = BuildLookup(payload.properties);
            int applied = 0, skipped = 0;

            var iterator = so.GetIterator();
            bool enter = true;
            while (iterator.NextVisible(enter))
            {
                enter = iterator.propertyType == SerializedPropertyType.Generic;
                if (iterator.propertyPath == "m_Script") continue;
                if (iterator.propertyType == SerializedPropertyType.Generic) continue;

                string raw = FindValue(lookup, iterator.propertyPath);
                if (raw == null)
                {
                    skipped++;
                    continue;
                }

                if (PropertySerializer.Deserialize(iterator, raw))
                    applied++;
                else
                    skipped++;
            }

            so.ApplyModifiedProperties();

            bool typeMismatch = component.GetType().Name != payload.shortTypeName;
            string mismatchNote = typeMismatch ? " <color=yellow>[type mismatch — cross-type paste]</color>" : "";
            string msg = $"Pasted <b>{payload.shortTypeName}</b> → <b>{component.GetType().Name}</b>: {applied} applied, {skipped} skipped{mismatchNote}";

            if (applied == 0 && typeMismatch)
                Debug.LogWarning($"[CopyPasteComponents] {msg}\nTip: right-click the <b>{payload.shortTypeName}</b> component directly to paste onto it.");
            else
                Debug.Log($"[CopyPasteComponents] {msg}");

            return PasteResult.Ok(applied, skipped, msg);
        }

        // ─── Add as new component ─────────────────────────────────────────────────

        /// <summary>
        /// Adds a new component of the clipboard's type to <paramref name="go"/> and
        /// applies all stored property values — equivalent to Unity's "Paste Component As New".
        /// </summary>
        public static PasteResult AddComponentFromClipboard(GameObject go)
        {
            if (go == null) return PasteResult.Fail("Target GameObject is null.");

            ClipboardPayload payload = LoadPayload();
            if (payload == null) return PasteResult.Fail("Clipboard is empty.");

            Type type = FindComponentType(payload);
            if (type == null)
                return PasteResult.Fail(
                    $"Type '{payload.shortTypeName}' not found in this project.\n" +
                    "Make sure the required script or package is imported.");

            Component component = Undo.AddComponent(go, type);
            if (component == null)
                return PasteResult.Fail($"Unity could not add '{payload.shortTypeName}' to '{go.name}'.");

            var result = PasteToComponent(component);
            Debug.Log($"[CopyPasteComponents] Added new <b>{payload.shortTypeName}</b> to <b>{go.name}</b>: {result.Applied} applied, {result.Skipped} skipped");
            return result;
        }

        // ─── Type resolution ──────────────────────────────────────────────────────

        // Cache survives until next domain reload (assembly recompile clears it automatically).
        static readonly Dictionary<string, Type> _typeCache = new Dictionary<string, Type>(StringComparer.Ordinal);

        /// <summary>
        /// Finds the Component Type for the given payload using a multi-strategy search:
        /// 1. Stored AssemblyQualifiedName (exact, works when versions match)
        /// 2. Scan all loaded assemblies by short type name (cross-version fallback)
        /// </summary>
        public static Type FindComponentType(ClipboardPayload payload)
        {
            if (payload == null) return null;

            string cacheKey = payload.componentTypeName ?? payload.shortTypeName;
            if (_typeCache.TryGetValue(cacheKey, out Type cached)) return cached;

            // Strategy 1: exact assembly-qualified name
            if (!string.IsNullOrEmpty(payload.componentTypeName))
            {
                Type t = Type.GetType(payload.componentTypeName);
                if (t != null && typeof(Component).IsAssignableFrom(t) && !t.IsAbstract)
                    return Cache(cacheKey, t);
            }

            // Strategy 2: scan all loaded assemblies by short name
            // Prefer user assemblies (Assembly-CSharp) over engine ones to match custom scripts first.
            var assemblies = AppDomain.CurrentDomain.GetAssemblies();
            Array.Sort(assemblies, (a, b) =>
            {
                bool aUser = a.FullName.StartsWith("Assembly-CSharp", StringComparison.Ordinal);
                bool bUser = b.FullName.StartsWith("Assembly-CSharp", StringComparison.Ordinal);
                return bUser.CompareTo(aUser); // user assemblies first
            });

            foreach (var asm in assemblies)
            {
                Type[] types;
                try { types = asm.GetTypes(); }
                catch (ReflectionTypeLoadException ex) { types = ex.Types; }
                catch { continue; }

                foreach (var t in types)
                {
                    if (t == null) continue;
                    if (!typeof(Component).IsAssignableFrom(t)) continue;
                    if (t.IsAbstract) continue;
                    if (t.Name == payload.shortTypeName)
                        return Cache(cacheKey, t);
                }
            }

            return Cache(cacheKey, null);
        }

        static Type Cache(string key, Type t) { _typeCache[key] = t; return t; }

        // ─── Paste from history ───────────────────────────────────────────────────

        public static PasteResult PasteFromHistory(Component component, int historyIndex)
        {
            var history = LoadHistory();
            if (history == null || historyIndex >= history.entries.Count)
                return PasteResult.Fail("History entry not found.");

            var entry = history.entries[historyIndex];
            ClipboardPayload payload;
            try { payload = JsonUtility.FromJson<ClipboardPayload>(entry.payloadJson); }
            catch { return PasteResult.Fail("Could not parse history entry."); }

            // temporarily override file so PasteToComponent reads this entry
            string orig = File.Exists(ClipboardFile) ? File.ReadAllText(ClipboardFile) : null;
            File.WriteAllText(ClipboardFile, entry.payloadJson, System.Text.Encoding.UTF8);
            var result = PasteToComponent(component);
            if (orig != null) File.WriteAllText(ClipboardFile, orig, System.Text.Encoding.UTF8);
            else File.Delete(ClipboardFile);
            return result;
        }

        // ─── Query ────────────────────────────────────────────────────────────────

        public static bool HasClipboard() => File.Exists(ClipboardFile);

        public static ClipboardPayload LoadPayload()
        {
            if (!File.Exists(ClipboardFile)) return null;
            try
            {
                string json = File.ReadAllText(ClipboardFile, System.Text.Encoding.UTF8);
                return JsonUtility.FromJson<ClipboardPayload>(json);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[CopyPasteComponents] Could not read clipboard: {e.Message}");
                return null;
            }
        }

        public static ClipboardHistory LoadHistory()
        {
            if (!File.Exists(HistoryFile)) return new ClipboardHistory();
            try
            {
                string json = File.ReadAllText(HistoryFile, System.Text.Encoding.UTF8);
                return JsonUtility.FromJson<ClipboardHistory>(json) ?? new ClipboardHistory();
            }
            catch { return new ClipboardHistory(); }
        }

        public static void ClearHistory()
        {
            if (File.Exists(HistoryFile)) File.Delete(HistoryFile);
        }

        // ─── Internals ────────────────────────────────────────────────────────────

        static void CollectProperties(SerializedObject so, List<ClipboardPayload.PropertyEntry> list)
        {
            var iterator = so.GetIterator();
            bool enter = true;
            while (iterator.NextVisible(enter))
            {
                enter = iterator.propertyType == SerializedPropertyType.Generic;
                if (iterator.propertyPath == "m_Script") continue;
                if (iterator.propertyType == SerializedPropertyType.Generic) continue;
                if (iterator.propertyType == SerializedPropertyType.ManagedReference) continue;

                string value = PropertySerializer.Serialize(iterator);
                if (value == "null") continue;

                list.Add(new ClipboardPayload.PropertyEntry
                {
                    path     = iterator.propertyPath,
                    typeName = iterator.propertyType.ToString(),
                    value    = value,
                    depth    = iterator.depth,
                });
            }
        }

        static Dictionary<string, string> BuildLookup(List<ClipboardPayload.PropertyEntry> entries)
        {
            var dict = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var e in entries)
                dict[e.path] = e.value;
            return dict;
        }

        static string FindValue(Dictionary<string, string> lookup, string path)
        {
            if (lookup.TryGetValue(path, out string val)) return val;

            if (PasteMode == PasteMode.Lenient)
            {
                // fallback: match by leaf property name
                string leaf = LeafName(path);
                foreach (var kv in lookup)
                {
                    if (LeafName(kv.Key) == leaf) return kv.Value;
                }
            }
            return null;
        }

        static string LeafName(string path)
        {
            int dot = path.LastIndexOf('.');
            return dot >= 0 ? path.Substring(dot + 1) : path;
        }

        static void EnsureDir()
        {
            if (!Directory.Exists(ClipboardDir))
                Directory.CreateDirectory(ClipboardDir);
        }

        static void AppendHistory(string shortType, string capturedAt, string payloadJson)
        {
            var history = LoadHistory();
            history.entries.Insert(0, new ClipboardHistory.HistoryEntry
            {
                shortTypeName = shortType,
                capturedAt    = capturedAt,
                payloadJson   = payloadJson,
            });
            if (history.entries.Count > MaxHistory)
                history.entries.RemoveRange(MaxHistory, history.entries.Count - MaxHistory);

            EnsureDir();
            File.WriteAllText(HistoryFile, JsonUtility.ToJson(history, prettyPrint: true), System.Text.Encoding.UTF8);
        }
    }

    // ─── Result type ──────────────────────────────────────────────────────────────

    public class PasteResult
    {
        public bool Success;
        public int Applied;
        public int Skipped;
        public string Message;

        public static PasteResult Ok(int applied, int skipped, string msg)   => new PasteResult { Success = true,  Applied = applied, Skipped = skipped, Message = msg };
        public static PasteResult Fail(string msg)                            => new PasteResult { Success = false, Message = msg };
    }
}
