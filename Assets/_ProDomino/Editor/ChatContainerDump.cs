using System.IO;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace ProDomino.EditorTools
{
    /// <summary>Temporary inspection helper: dumps the in-game Chat_Container hierarchy to Temp/ChatContainerDump.txt.</summary>
    public static class ChatContainerDump
    {
        const string Path = "MiddleScreen_Scalable/InnerScreen/GameModeSelectUI_NavPanel/GameView/Chat_Container";

        [MenuItem("Tools/Chat UI/Dump Chat_Container")]
        public static void Dump()
        {
            var root = FindInScene(Path);
            var sb = new StringBuilder();
            if (!root) sb.AppendLine("NOT FOUND");
            else Walk(root.transform, 0, sb);
            File.WriteAllText("Temp/ChatContainerDump.txt", sb.ToString());
            Debug.Log("Chat_Container dumped");
        }

        public static GameObject FindInScene(string path)
        {
            foreach (var go in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
            {
                var t = FindRec(go.transform, path);
                if (t) return t.gameObject;
            }
            return null;
        }

        static Transform FindRec(Transform t, string path)
        {
            var f = t.Find(path);
            if (f) return f;
            foreach (Transform c in t) { var r = FindRec(c, path); if (r) return r; }
            return null;
        }

        static void Walk(Transform t, int d, StringBuilder sb)
        {
            var rt = t as RectTransform;
            var pad = new string(' ', d * 2);
            sb.Append(pad).Append(t.name).Append(t.gameObject.activeSelf ? "" : " [inactive]");
            if (rt) sb.Append($" amin{rt.anchorMin} amax{rt.anchorMax} piv{rt.pivot} pos{rt.anchoredPosition} size{rt.sizeDelta} rect{rt.rect.size}");
            sb.AppendLine();
            foreach (var c in t.GetComponents<Component>())
            {
                if (c is Transform) continue;
                sb.Append(pad).Append("  - ").Append(c ? c.GetType().Name : "MISSING");
                switch (c)
                {
                    case TMP_Text tx: sb.Append($" '{tx.text}' font={(tx.font ? tx.font.name : "-")} size={tx.fontSize} col={tx.color} align={tx.alignment} style={tx.fontStyle} auto={tx.enableAutoSizing}"); break;
                    case Image im: sb.Append($" sprite={(im.sprite ? im.sprite.name : "-")} col={im.color} type={im.type} ppum={im.pixelsPerUnitMultiplier} en={im.enabled}"); break;
                    case HorizontalOrVerticalLayoutGroup lg: sb.Append($" pad={lg.padding} sp={lg.spacing} align={lg.childAlignment} ctrl={lg.childControlWidth}/{lg.childControlHeight} expand={lg.childForceExpandWidth}/{lg.childForceExpandHeight}"); break;
                    case LayoutElement le: sb.Append($" ign={le.ignoreLayout} min={le.minWidth}x{le.minHeight} pref={le.preferredWidth}x{le.preferredHeight} flex={le.flexibleWidth}x{le.flexibleHeight}"); break;
                    case ContentSizeFitter cf: sb.Append($" {cf.horizontalFit}/{cf.verticalFit}"); break;
                    case Button b: sb.Append($" calls={b.onClick.GetPersistentEventCount()}"); for (int i = 0; i < b.onClick.GetPersistentEventCount(); i++) sb.Append($" [{b.onClick.GetPersistentTarget(i)}.{b.onClick.GetPersistentMethodName(i)}]"); break;
                    case MonoBehaviour mb:
                        var so = new SerializedObject(mb); var p = so.GetIterator(); p.NextVisible(true);
                        while (p.NextVisible(false)) if (p.propertyType == SerializedPropertyType.ObjectReference && p.objectReferenceValue) sb.Append($" {p.name}={p.objectReferenceValue.name}");
                        break;
                }
                sb.AppendLine();
            }
            var src = PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject);
            if (PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject)) sb.Append(pad).AppendLine("  * prefab root: " + AssetDatabase.GetAssetPath(src));
            foreach (Transform c in t) Walk(c, d + 1, sb);
        }
    }
}
