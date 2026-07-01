using System;
using System.Collections.Generic;

namespace CopyPasteComponents
{
    [Serializable]
    public class ClipboardPayload
    {
        public string schemaVersion = "1.0";
        public string componentTypeName;
        public string shortTypeName;
        public string unityVersion;
        public string capturedAt;
        public string sourceGameObject;
        public List<PropertyEntry> properties = new List<PropertyEntry>();

        [Serializable]
        public class PropertyEntry
        {
            public string path;
            public string typeName;
            public string value;
            public int depth;
        }
    }

    [Serializable]
    public class ClipboardHistory
    {
        public List<HistoryEntry> entries = new List<HistoryEntry>();

        [Serializable]
        public class HistoryEntry
        {
            public string shortTypeName;
            public string capturedAt;
            public string payloadJson;
        }
    }

    public enum PasteMode
    {
        Strict,     // only paste properties with exact path match
        Lenient,    // match by property name ignoring parent path
    }
}
