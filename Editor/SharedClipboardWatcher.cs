using System.IO;
using UnityEditor;
using UnityEngine;

namespace CopyPasteComponents
{
    /// <summary>
    /// Watches the shared clipboard file for changes made by other Unity instances.
    /// FileSystemWatcher runs on a background thread; all Unity API calls are
    /// marshalled back to the main thread via EditorApplication.update.
    /// </summary>
    [InitializeOnLoad]
    public static class SharedClipboardWatcher
    {
        static FileSystemWatcher _watcher;
        static volatile bool     _pendingNotify;
        static volatile bool     _active;

        // ─── Boot ─────────────────────────────────────────────────────────────────

        static SharedClipboardWatcher()
        {
            EditorApplication.update          += OnEditorUpdate;
            EditorApplication.quitting        += Teardown;
            AssemblyReloadEvents.beforeAssemblyReload += Teardown;
            StartWatching();
        }

        // ─── Public API ───────────────────────────────────────────────────────────

        public static bool IsActive => _active;

        public static void Restart()
        {
            Teardown();
            StartWatching();
        }

        // ─── Setup / teardown ─────────────────────────────────────────────────────

        static void StartWatching()
        {
            string dir = Path.GetDirectoryName(ClipboardCore.ClipboardFile);
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);

            try
            {
                _watcher = new FileSystemWatcher(dir, "clipboard.json")
                {
                    NotifyFilter            = NotifyFilters.LastWrite | NotifyFilters.Size,
                    EnableRaisingEvents     = true,
                    IncludeSubdirectories   = false,
                };

                _watcher.Changed += OnFileEvent;
                _watcher.Created += OnFileEvent;
                _active = true;
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[CopyPasteComponents] FileSystemWatcher could not start: {e.Message}");
                _active = false;
            }
        }

        static void Teardown()
        {
            _active = false;
            if (_watcher == null) return;
            _watcher.EnableRaisingEvents = false;
            _watcher.Dispose();
            _watcher = null;
        }

        // ─── FSW callback (background thread) ────────────────────────────────────

        static void OnFileEvent(object sender, FileSystemEventArgs e)
        {
            _pendingNotify = true; // volatile write — safe from any thread
        }

        // ─── Main thread pump ─────────────────────────────────────────────────────

        static void OnEditorUpdate()
        {
            if (!_pendingNotify) return;
            _pendingNotify = false;
            ClipboardCore.RaiseClipboardChanged();
        }
    }
}
