using System;
using System.Globalization;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace CopyPasteComponents
{
    /// <summary>
    /// Converts SerializedProperty values to/from portable JSON strings.
    /// Handles all SerializedPropertyType variants for cross-version compatibility.
    /// </summary>
    public static class PropertySerializer
    {
        const string NULL = "null";

        // ─── Serialize ────────────────────────────────────────────────────────────

        public static string Serialize(SerializedProperty p)
        {
            switch (p.propertyType)
            {
                case SerializedPropertyType.Integer:
                case SerializedPropertyType.LayerMask:
                case SerializedPropertyType.Character:
                case SerializedPropertyType.ArraySize:
                    return p.intValue.ToString(CultureInfo.InvariantCulture);

                case SerializedPropertyType.Boolean:
                    return p.boolValue ? "true" : "false";

                case SerializedPropertyType.Float:
                    return p.type == "double"
                        ? p.doubleValue.ToString("R", CultureInfo.InvariantCulture)
                        : p.floatValue.ToString("R", CultureInfo.InvariantCulture);

                case SerializedPropertyType.String:
                    return JsonString(p.stringValue);

                case SerializedPropertyType.Enum:
                    return p.enumValueIndex.ToString(CultureInfo.InvariantCulture);

                case SerializedPropertyType.Color:
                    return SerializeColor(p.colorValue);

                case SerializedPropertyType.Vector2:
                    return SerializeV2(p.vector2Value);

                case SerializedPropertyType.Vector3:
                    return SerializeV3(p.vector3Value);

                case SerializedPropertyType.Vector4:
                    return SerializeV4(p.vector4Value);

                case SerializedPropertyType.Quaternion:
                    var q = p.quaternionValue;
                    return $"[{F(q.x)},{F(q.y)},{F(q.z)},{F(q.w)}]";

                case SerializedPropertyType.Rect:
                    var r = p.rectValue;
                    return $"[{F(r.x)},{F(r.y)},{F(r.width)},{F(r.height)}]";

                case SerializedPropertyType.Bounds:
                    var b = p.boundsValue;
                    return $"[{F(b.center.x)},{F(b.center.y)},{F(b.center.z)},{F(b.size.x)},{F(b.size.y)},{F(b.size.z)}]";

                case SerializedPropertyType.Vector2Int:
                    var v2i = p.vector2IntValue;
                    return $"[{v2i.x},{v2i.y}]";

                case SerializedPropertyType.Vector3Int:
                    var v3i = p.vector3IntValue;
                    return $"[{v3i.x},{v3i.y},{v3i.z}]";

                case SerializedPropertyType.RectInt:
                    var ri = p.rectIntValue;
                    return $"[{ri.x},{ri.y},{ri.width},{ri.height}]";

                case SerializedPropertyType.BoundsInt:
                    var bi = p.boundsIntValue;
                    return $"[{bi.position.x},{bi.position.y},{bi.position.z},{bi.size.x},{bi.size.y},{bi.size.z}]";

                case SerializedPropertyType.AnimationCurve:
                    return SerializeAnimCurve(p.animationCurveValue);

                case SerializedPropertyType.Gradient:
                    return SerializeGradient(p.gradientValue);

                case SerializedPropertyType.ObjectReference:
                    return SerializeObjectRef(p.objectReferenceValue);

#if UNITY_2021_1_OR_NEWER
                case SerializedPropertyType.Hash128:
                    return JsonString(p.hash128Value.ToString());
#endif

                default:
                    return NULL;
            }
        }

        // ─── Deserialize ──────────────────────────────────────────────────────────

        public static bool Deserialize(SerializedProperty p, string raw)
        {
            if (string.IsNullOrEmpty(raw) || raw == NULL) return false;

            try
            {
                switch (p.propertyType)
                {
                    case SerializedPropertyType.Integer:
                    case SerializedPropertyType.LayerMask:
                    case SerializedPropertyType.Character:
                    case SerializedPropertyType.ArraySize:
                        p.intValue = int.Parse(raw, CultureInfo.InvariantCulture);
                        return true;

                    case SerializedPropertyType.Boolean:
                        p.boolValue = raw == "true";
                        return true;

                    case SerializedPropertyType.Float:
                        if (p.type == "double")
                            p.doubleValue = double.Parse(raw, CultureInfo.InvariantCulture);
                        else
                            p.floatValue = float.Parse(raw, CultureInfo.InvariantCulture);
                        return true;

                    case SerializedPropertyType.String:
                        p.stringValue = UnJsonString(raw);
                        return true;

                    case SerializedPropertyType.Enum:
                        p.enumValueIndex = int.Parse(raw, CultureInfo.InvariantCulture);
                        return true;

                    case SerializedPropertyType.Color:
                        p.colorValue = DeserializeColor(raw);
                        return true;

                    case SerializedPropertyType.Vector2:
                        var f2 = ParseFloats(raw);
                        p.vector2Value = new Vector2(f2[0], f2[1]);
                        return true;

                    case SerializedPropertyType.Vector3:
                        var f3 = ParseFloats(raw);
                        p.vector3Value = new Vector3(f3[0], f3[1], f3[2]);
                        return true;

                    case SerializedPropertyType.Vector4:
                        var f4 = ParseFloats(raw);
                        p.vector4Value = new Vector4(f4[0], f4[1], f4[2], f4[3]);
                        return true;

                    case SerializedPropertyType.Quaternion:
                        var fq = ParseFloats(raw);
                        p.quaternionValue = new Quaternion(fq[0], fq[1], fq[2], fq[3]);
                        return true;

                    case SerializedPropertyType.Rect:
                        var fr = ParseFloats(raw);
                        p.rectValue = new Rect(fr[0], fr[1], fr[2], fr[3]);
                        return true;

                    case SerializedPropertyType.Bounds:
                        var fb = ParseFloats(raw);
                        p.boundsValue = new Bounds(
                            new Vector3(fb[0], fb[1], fb[2]),
                            new Vector3(fb[3], fb[4], fb[5]));
                        return true;

                    case SerializedPropertyType.Vector2Int:
                        var i2 = ParseInts(raw);
                        p.vector2IntValue = new Vector2Int(i2[0], i2[1]);
                        return true;

                    case SerializedPropertyType.Vector3Int:
                        var i3 = ParseInts(raw);
                        p.vector3IntValue = new Vector3Int(i3[0], i3[1], i3[2]);
                        return true;

                    case SerializedPropertyType.RectInt:
                        var ir = ParseInts(raw);
                        p.rectIntValue = new RectInt(ir[0], ir[1], ir[2], ir[3]);
                        return true;

                    case SerializedPropertyType.BoundsInt:
                        var ib = ParseInts(raw);
                        p.boundsIntValue = new BoundsInt(
                            new Vector3Int(ib[0], ib[1], ib[2]),
                            new Vector3Int(ib[3], ib[4], ib[5]));
                        return true;

                    case SerializedPropertyType.AnimationCurve:
                        p.animationCurveValue = DeserializeAnimCurve(raw);
                        return true;

                    case SerializedPropertyType.Gradient:
                        p.gradientValue = DeserializeGradient(raw);
                        return true;

                    case SerializedPropertyType.ObjectReference:
                        var obj = DeserializeObjectRef(raw);
                        if (obj != null) { p.objectReferenceValue = obj; return true; }
                        return false;

#if UNITY_2021_1_OR_NEWER
                    case SerializedPropertyType.Hash128:
                        try { p.hash128Value = Hash128.Parse(UnJsonString(raw)); return true; }
                        catch { return false; }
#endif
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[CopyPasteComponents] Could not deserialize '{p.propertyPath}': {e.Message}");
            }
            return false;
        }

        // ─── AnimationCurve ───────────────────────────────────────────────────────

        static string SerializeAnimCurve(AnimationCurve curve)
        {
            if (curve == null) return NULL;
            var sb = new StringBuilder("[");
            for (int i = 0; i < curve.length; i++)
            {
                var k = curve[i];
                if (i > 0) sb.Append(',');
                sb.Append($"[{F(k.time)},{F(k.value)},{F(k.inTangent)},{F(k.outTangent)},{(int)k.weightedMode},{F(k.inWeight)},{F(k.outWeight)}]");
            }
            sb.Append(']');
            return sb.ToString();
        }

        static AnimationCurve DeserializeAnimCurve(string raw)
        {
            var curve = new AnimationCurve();
            raw = raw.Trim('[', ']');
            if (string.IsNullOrEmpty(raw)) return curve;

            int depth = 0, start = 0;
            for (int i = 0; i <= raw.Length; i++)
            {
                char c = i < raw.Length ? raw[i] : ',';
                if (c == '[') depth++;
                else if (c == ']') depth--;
                else if (c == ',' && depth == 0)
                {
                    var f = ParseFloats(raw.Substring(start, i - start));
                    var key = new Keyframe(f[0], f[1], f[2], f[3]);
                    key.weightedMode = (WeightedMode)(int)f[4];
                    key.inWeight = f[5];
                    key.outWeight = f[6];
                    curve.AddKey(key);
                    start = i + 1;
                }
            }
            return curve;
        }

        // ─── Gradient ─────────────────────────────────────────────────────────────

        static string SerializeGradient(Gradient g)
        {
            if (g == null) return NULL;
            var sb = new StringBuilder();
            sb.Append($"{{\"mode\":{(int)g.mode},\"colors\":[");
            for (int i = 0; i < g.colorKeys.Length; i++)
            {
                var k = g.colorKeys[i];
                if (i > 0) sb.Append(',');
                sb.Append($"[{F(k.time)},{F(k.color.r)},{F(k.color.g)},{F(k.color.b)},{F(k.color.a)}]");
            }
            sb.Append("],\"alphas\":[");
            for (int i = 0; i < g.alphaKeys.Length; i++)
            {
                var k = g.alphaKeys[i];
                if (i > 0) sb.Append(',');
                sb.Append($"[{F(k.time)},{F(k.alpha)}]");
            }
            sb.Append("]}");
            return sb.ToString();
        }

        static Gradient DeserializeGradient(string raw)
        {
            var g = new Gradient();
            try
            {
                int modeIdx = raw.IndexOf("\"mode\":", StringComparison.Ordinal) + 7;
                int modeEnd = raw.IndexOf(',', modeIdx);
                g.mode = (GradientMode)int.Parse(raw.Substring(modeIdx, modeEnd - modeIdx));

                var colorKeys = ParseKeyArrays(raw, "\"colors\":");
                var ck = new GradientColorKey[colorKeys.Count];
                for (int i = 0; i < colorKeys.Count; i++)
                    ck[i] = new GradientColorKey(new Color(colorKeys[i][1], colorKeys[i][2], colorKeys[i][3], colorKeys[i][4]), colorKeys[i][0]);

                var alphaKeys = ParseKeyArrays(raw, "\"alphas\":");
                var ak = new GradientAlphaKey[alphaKeys.Count];
                for (int i = 0; i < alphaKeys.Count; i++)
                    ak[i] = new GradientAlphaKey(alphaKeys[i][1], alphaKeys[i][0]);

                g.SetKeys(ck, ak);
            }
            catch { }
            return g;
        }

        // ─── ObjectReference ──────────────────────────────────────────────────────

        static string SerializeObjectRef(UnityEngine.Object obj)
        {
            if (obj == null) return NULL;
            string path = AssetDatabase.GetAssetPath(obj);
            if (string.IsNullOrEmpty(path)) return NULL; // scene instance — skip
            string guid = AssetDatabase.AssetPathToGUID(path);
            string typeName = obj.GetType().FullName;
            return $"{{\"guid\":\"{guid}\",\"type\":\"{typeName}\"}}";
        }

        static UnityEngine.Object DeserializeObjectRef(string raw)
        {
            if (raw == NULL || !raw.StartsWith("{")) return null;
            int gi = raw.IndexOf("\"guid\":\"", StringComparison.Ordinal) + 8;
            int ge = raw.IndexOf('"', gi);
            string guid = raw.Substring(gi, ge - gi);
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (string.IsNullOrEmpty(path)) return null;

            int ti = raw.IndexOf("\"type\":\"", StringComparison.Ordinal) + 8;
            int te = raw.IndexOf('"', ti);
            string typeName = raw.Substring(ti, te - ti);
            Type type = Type.GetType(typeName) ?? typeof(UnityEngine.Object);
            return AssetDatabase.LoadAssetAtPath(path, type);
        }

        // ─── Helpers ──────────────────────────────────────────────────────────────

        static string F(float v)  => v.ToString("R", CultureInfo.InvariantCulture);
        static string F(double v) => v.ToString("R", CultureInfo.InvariantCulture);

        static string SerializeColor(Color c) => $"[{F(c.r)},{F(c.g)},{F(c.b)},{F(c.a)}]";
        static Color  DeserializeColor(string raw) { var f = ParseFloats(raw); return new Color(f[0], f[1], f[2], f[3]); }

        static string SerializeV2(Vector2 v) => $"[{F(v.x)},{F(v.y)}]";
        static string SerializeV3(Vector3 v) => $"[{F(v.x)},{F(v.y)},{F(v.z)}]";
        static string SerializeV4(Vector4 v) => $"[{F(v.x)},{F(v.y)},{F(v.z)},{F(v.w)}]";

        static string JsonString(string s)
        {
            if (s == null) return NULL;
            return "\"" + s.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n").Replace("\r", "\\r") + "\"";
        }

        static string UnJsonString(string raw)
        {
            if (raw == NULL || raw.Length < 2) return "";
            return raw.Substring(1, raw.Length - 2)
                .Replace("\\\"", "\"").Replace("\\n", "\n").Replace("\\r", "\r").Replace("\\\\", "\\");
        }

        static float[] ParseFloats(string raw)
        {
            raw = raw.Trim('[', ']');
            var parts = raw.Split(',');
            var result = new float[parts.Length];
            for (int i = 0; i < parts.Length; i++)
                result[i] = float.Parse(parts[i].Trim(), CultureInfo.InvariantCulture);
            return result;
        }

        static int[] ParseInts(string raw)
        {
            raw = raw.Trim('[', ']');
            var parts = raw.Split(',');
            var result = new int[parts.Length];
            for (int i = 0; i < parts.Length; i++)
                result[i] = int.Parse(parts[i].Trim(), CultureInfo.InvariantCulture);
            return result;
        }

        static System.Collections.Generic.List<float[]> ParseKeyArrays(string json, string key)
        {
            var result = new System.Collections.Generic.List<float[]>();
            int start = json.IndexOf(key, StringComparison.Ordinal) + key.Length;
            int end = json.IndexOf(']', json.IndexOf('[', start)) + 1;
            // find the outer array
            int depth = 0, s = -1;
            for (int i = start; i < json.Length; i++)
            {
                if (json[i] == '[') { if (depth++ == 0 && s == -1) s = i; }
                else if (json[i] == ']')
                {
                    if (--depth == 0) { end = i + 1; break; }
                }
            }
            string inner = json.Substring(s + 1, end - s - 2).Trim();
            if (string.IsNullOrEmpty(inner)) return result;

            int d = 0, from = 0;
            for (int i = 0; i <= inner.Length; i++)
            {
                char c = i < inner.Length ? inner[i] : ',';
                if (c == '[') d++;
                else if (c == ']') d--;
                else if (c == ',' && d == 0)
                {
                    result.Add(ParseFloats(inner.Substring(from, i - from)));
                    from = i + 1;
                }
            }
            return result;
        }
    }
}
