using System.IO;
using System.Linq;
using System.Reflection;
using ProDomino.RelayMultiplayer;
using ProDomino.Shared;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace ProDomino.EditorTools
{
    /// <summary>
    /// Renders the in-game Chat_Container to Temp/chat_render.png without touching the open scene:
    /// the main canvas is copied into a preview scene, filled with sample players and messages, and rendered offscreen.
    /// </summary>
    public static class ChatContainerRender
    {
        const string ChatPath = "MiddleScreen_Scalable/InnerScreen/GameModeSelectUI_NavPanel/GameView/Chat_Container";

        [MenuItem("Tools/Chat UI/Render Preview PNG")]
        public static void Render()
        {
            var sceneChat = ChatContainerDump.FindInScene(ChatPath);
            if (!sceneChat) { Debug.LogError("Chat_Container not found"); return; }
            var sceneCanvas = sceneChat.GetComponentsInParent<Canvas>(true).Last();

            var scene = EditorSceneManager.NewPreviewScene();
            var rt = new RenderTexture(1920, 1080, 24);
            try
            {
                var camGo = new GameObject("PreviewCamera", typeof(Camera));
                SceneManager.MoveGameObjectToScene(camGo, scene);
                var cam = camGo.GetComponent<Camera>();
                cam.scene = scene;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.02f, 0.03f, 0.06f, 1f);
                cam.orthographic = true;
                cam.targetTexture = rt;
                cam.transform.position = new Vector3(0, 0, -100);

                var canvasCopy = Object.Instantiate(sceneCanvas.gameObject);
                SceneManager.MoveGameObjectToScene(canvasCopy, scene);
                canvasCopy.SetActive(true);
                var canvas = canvasCopy.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = cam;
                canvas.planeDistance = 50;

                var chat = canvasCopy.transform.Find(ChatPath);
                for (var t = chat; t; t = t.parent) t.gameObject.SetActive(true);
                for (var t = chat; t.parent; t = t.parent)
                    for (int i = t.GetSiblingIndex() + 1; i < t.parent.childCount; i++)
                        t.parent.GetChild(i).gameObject.SetActive(false);

                Populate(chat.gameObject);

                for (int pass = 0; pass < 3; pass++)
                {
                    Canvas.ForceUpdateCanvases();
                    foreach (var r in chat.GetComponentsInChildren<RectTransform>().Reverse())
                        LayoutRebuilder.ForceRebuildLayoutImmediate(r);
                    foreach (var tmp in chat.GetComponentsInChildren<TMP_Text>()) tmp.ForceMeshUpdate();
                }
                Canvas.ForceUpdateCanvases();
                cam.Render();

                // Crop around the chat (plus a margin for the tab that sits on its left edge).
                var corners = new Vector3[4];
                ((RectTransform)chat.GetChild(0)).GetWorldCorners(corners);
                var min = cam.WorldToScreenPoint(corners[0]);
                var max = cam.WorldToScreenPoint(corners[2]);
                int x0 = Mathf.Clamp((int)min.x - 30, 0, rt.width), y0 = Mathf.Clamp((int)min.y - 10, 0, rt.height);
                int x1 = Mathf.Clamp((int)max.x + 10, 0, rt.width), y1 = Mathf.Clamp((int)max.y + 10, 0, rt.height);

                RenderTexture.active = rt;
                var full = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
                full.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
                full.Apply();
                RenderTexture.active = null;
                File.WriteAllBytes("Temp/chat_render_full.png", full.EncodeToPNG());

                var crop = new Texture2D(Mathf.Max(1, x1 - x0), Mathf.Max(1, y1 - y0), TextureFormat.RGB24, false);
                crop.SetPixels(full.GetPixels(x0, y0, crop.width, crop.height));
                crop.Apply();
                File.WriteAllBytes("Temp/chat_render.png", crop.EncodeToPNG());
                int cw = crop.width, ch = crop.height;
                Object.DestroyImmediate(full);
                Object.DestroyImmediate(crop);
                Debug.Log($"Chat render saved ({cw}x{ch}) rect {min}..{max}");
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
                rt.Release();
                Object.DestroyImmediate(rt);
            }
        }

        static void Populate(GameObject chat)
        {
            var manager = chat.GetComponentInChildren<LobbyChatManager>(true);
            var so = new SerializedObject(manager);
            var prefab = so.FindProperty("messageChatPrefab").objectReferenceValue as GameObject;
            var content = so.FindProperty("messagesContainer").objectReferenceValue as RectTransform;

            // The emoji grid is hidden at runtime until its button is pressed.
            var emojis = chat.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "EmojisPanel");
            if (emojis) emojis.gameObject.SetActive(false);

            var names = new[] { "You", "Dianne", "Tracker", "Ewo" };
            var entries = chat.GetComponentsInChildren<LobbyChatEntry>(true);
            for (int i = 0; i < entries.Length; i++)
            {
                var entry = entries[i];
                entry.gameObject.SetActive(i < names.Length);
                if (i >= names.Length) continue;
                var avatar = entry.GetComponentsInChildren<Image>(true).FirstOrDefault(im => im.name == "Avatar");
                var tier = entry.GetComponentsInChildren<Image>(true).FirstOrDefault(im => im.name == "Image");
                entry.Configure(avatar ? avatar.sprite : null, "#000" + i, names[i], null, tier ? tier.sprite : null, tier ? tier.sprite : null, 0);
            }
            typeof(LobbyChatManager).GetMethod("UpdateChatHeaderAvatars", BindingFlags.Instance | BindingFlags.NonPublic)?.Invoke(manager, null);

            Spawn(prefab, content, false, "Dianne Russell", "Welcome back! Let's get started with some fun domino gameplay!");
            Spawn(prefab, content, true, "You", "Welcome back! Let's jump into the exciting world of domino games!");
        }

        static void Spawn(GameObject prefab, Transform parent, bool own, string sender, string text)
        {
            var go = Object.Instantiate(prefab, parent);
            go.SetActive(true);
            if (own) go.GetComponent<HorizontalLayoutGroup>().reverseArrangement = true;
            go.GetComponent<MessageChatContainer>().SetMessageData(own ? 0 : 1, 0, "p", sender, "12:00 PM", text, null, null);
        }
    }
}
