using System.Collections.Generic;
using ProDomino.Shared;
using ProDomino.Shared.Responsive;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using static ProDomino.Dashboard.Editor.PdUiKit;

namespace ProDomino.Dashboard.Editor
{
    // Portrait layout of the Login and Create Account cards, from the Figma "Mobile Responsive UI" page,
    // section "Onboarding Flow" (frames "Login" 481:458 and "Registration", 402x874 pt).
    // Units: Figma mobile points x 2 (the 804 wide portrait reference).
    //
    // Figma card: 370 pt wide (16 pt screen margin, which FitInArea keeps), 16 pt inner padding,
    // logo 192x28, title 24 pt, subtitle 12 pt, labels 14 pt, fields 338x46 with a 12 pt gap under
    // the label and 20 pt between groups, primary button 338x48, Google / Facebook stacked 46 pt
    // high, 32 pt between actions, footer link 14 pt.
    //
    // Only ResponsiveElement portrait values and portrait-only behaviours are added: the desktop /
    // WebGL layout is untouched. Separate menu item: it only resets the elements below.
    internal static partial class MobileLayoutBuilder
    {
        private const string AuthPrimarySprite = "Assets/_ProDomino/Dashboard/Generated/Auth_PrimaryBtn.png";

        private const float AuthCardW = 740f, AuthPadX = 32f, AuthPadTop = 72f, AuthPadBottom = 80f;
        private const float AuthW = AuthCardW - 2f * AuthPadX; // 676
        private const float AuthLabelH = 36f, AuthFieldH = 92f, AuthButtonH = 96f, AuthSocialH = 92f;
        private const float AuthLabelFont = 28f, AuthSmallFont = 24f;

        private static readonly HashSet<Transform> authTouched = new();

        [MenuItem("ProDomino/Mobile/Build Auth Portrait Layout (Login, Register)")]
        public static void BuildAuthPortrait()
        {
            var primary = AssetDatabase.LoadAssetAtPath<Sprite>(AuthPrimarySprite);
            if (!primary) throw new System.Exception("MOBILE: " + AuthPrimarySprite + " not found.");

            resetThisBuild.Clear();
            var root = PrefabUtility.LoadPrefabContents(CanvasPath);
            try
            {
                BuildAuthCards(root.transform, primary);
                PrefabUtility.SaveAsPrefabAsset(root, CanvasPath);
                Debug.Log("MOBILE_AUTH_DONE");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        internal static void BuildAuthCards(Transform root, Sprite primary)
        {
            authTouched.Clear();
            var auth = Deep(root, "Auth_Container");
            // The cards are centred in this container, which already starts under the header (and so
            // under the notch / status bar): keep its bottom clear of the home indicator / nav bar.
            AuthKeep(auth).Safe(ResponsiveElement.SafeEdges.Bottom);

            AuthCard(Need(auth, "SignIn_Container"), primary);
            AuthCard(Need(auth, "SignUp_Container"), primary);
        }

        private static void AuthCard(Transform card, Sprite primary)
        {
            var r = (RectTransform)card;
            var group = card.GetComponent<VerticalLayoutGroup>();
            Portrait(card).Rect(r.anchorMin, r.anchorMax, r.pivot, r.anchoredPosition, new Vector2(AuthCardW, r.sizeDelta.y))
                .Spacing(group ? group.spacing : 0f, new RectOffset((int)AuthPadX, (int)AuthPadX, (int)AuthPadTop, (int)AuthPadBottom));
            authTouched.Add(card);
            // Figma size exactly; FitInArea only scales it down where the screen is shorter than the card.
            var fit = card.GetComponent<FitInArea>();
            if (fit) { fit.PortraitMaxScale = 1f; EditorUtility.SetDirty(fit); }

            // Close button: 34 pt square, 7 pt from the top and 10 pt from the right edge.
            var close = card.Find("SignIn_Close_Button");
            if (close)
            {
                Portrait(close).Rect(Vector2.one, Vector2.one, Vector2.one, new Vector2(-20f, -14f), new Vector2(68f, 68f));
                var icon = close.Find("Icon");
                if (icon) AuthSize(icon, 32f, 32f);
            }

            var content = Need(card, "Auth_Content");
            AuthSize(content, AuthW, -1f).Spacing(58f);

            // Header: logo, title (+ wave emoji on Login), subtitle.
            var header = Need(content, "Auth_Header");
            AuthSize(header, AuthW, -1f).Spacing(36f);
            AuthSize(Need(header, "Auth_Logo"), 384f, 54f);
            var titles = Need(header, "Auth_Titles");
            AuthSize(titles, AuthW, -1f).Spacing(8f);
            var titleRow = titles.Find("Auth_TitleRow");
            if (titleRow)
            {
                AuthSize(titleRow, AuthW, 60f).Spacing(12f);
                foreach (Transform c in titleRow)
                {
                    if (c.GetComponent<TMP_Text>()) AuthSize(c, -1f, 60f).Font(48f);
                    else AuthSize(c, 52f, 52f);
                }
            }
            foreach (Transform c in titles)
            {
                if (c == titleRow || !c.GetComponent<TMP_Text>()) continue;
                if (c.name.EndsWith("_Header_Text")) AuthSize(c, AuthW, 60f).Font(48f);
                else if (c.name.EndsWith("_Description_Text")) AuthSize(c, 560f, 60f).Font(AuthSmallFont);
            }

            // Form: fields, options / consent rows, then the actions.
            var form = Need(content, "Auth_Form");
            AuthSize(form, AuthW, -1f).Spacing(80f);
            var fields = Need(form, "Auth_Fields");
            AuthSize(fields, AuthW, -1f).Spacing(40f);
            foreach (Transform c in fields)
            {
                if (c.name.EndsWith("_Group")) AuthFieldGroup(c);
                // Consent rows: 11 pt so "I agree to the Terms & Conditions of ProDomino" stays on one line.
                else if (c.GetComponent<Toggle>()) AuthCheckRow(c, AuthW, 44f, 40f, 22f);
                else if (c.name == "Auth_Options") AuthOptions(c);
            }

            var actions = Need(form, "Auth_Actions");
            AuthSize(actions, AuthW, -1f).Spacing(64f);
            foreach (Transform c in actions)
            {
                if (c.name == "SignIn_Button" || c.name == "SignUp_Button") AuthPrimary(c, primary);
                else if (c.name == "Auth_Socials") AuthSocials(c);
                else
                {
                    // Footer links ("Don't have an account? Create an Account", "Already have an account? Login").
                    AuthSize(c, AuthW, 36f);
                    foreach (var t in c.GetComponentsInChildren<TMP_Text>(true)) AuthFont(t.transform, AuthLabelFont);
                }
            }

            // Anything else in the content still at the desktop 720 width follows the portrait width.
            foreach (var rt in content.GetComponentsInChildren<RectTransform>(true))
                if (!authTouched.Contains(rt) && Mathf.Approximately(rt.sizeDelta.x, 720f) && Mathf.Approximately(rt.anchorMin.x, rt.anchorMax.x))
                    AuthSize(rt, AuthW, -1f);
        }

        // "Label / input / feedback" group.
        private static void AuthFieldGroup(Transform group)
        {
            AuthSize(group, AuthW, -1f).Spacing(20f);
            foreach (Transform c in group)
            {
                var input = c.GetComponent<TMP_InputField>();
                if (input) { AuthInput(c, input); continue; }
                if (!c.GetComponent<TMP_Text>()) continue;
                if (c.name.EndsWith("_Label")) AuthSize(c, AuthW, AuthLabelH).Font(AuthLabelFont);
                // Validation message: 12 pt, grows downwards (ContentSizeFitter), pushes the rest of the form.
                else AuthSize(c, AuthW, -1f).Font(AuthSmallFont);
            }
        }

        private static void AuthInput(Transform field, TMP_InputField input)
        {
            AuthSize(field, AuthW, AuthFieldH);
            var vision = field.GetComponentInChildren<Toggle>(true);
            var area = input.textViewport ? input.textViewport.transform : field.Find("Text Area");
            if (area)
            {
                var a = (RectTransform)area;
                // 20 pt text inset; password fields leave room for the eye button on the right.
                var right = vision ? 100f : 40f;
                Portrait(area).Rect(a.anchorMin, a.anchorMax, a.pivot, new Vector2((40f - right) / 2f, 0f), new Vector2(-(40f + right), -24f));
                authTouched.Add(area);
            }
            foreach (var t in field.GetComponentsInChildren<TMP_Text>(true)) AuthFont(t.transform, AuthLabelFont);
            if (vision)
            {
                var v = (RectTransform)vision.transform;
                Portrait(v).Rect(v.anchorMin, v.anchorMax, v.pivot, new Vector2(-44f, 0f), new Vector2(40f, 40f));
                authTouched.Add(v);
            }
        }

        // Checkbox + label row (Remember Me, Terms & Conditions, Data Treatment).
        private static void AuthCheckRow(Transform row, float w, float h, float box, float font)
        {
            AuthSize(row, w, h);
            var bg = row.Find("Background");
            if (bg)
            {
                AuthSize(bg, box, box);
                var check = bg.Find("Checkmark");
                if (check) AuthSize(check, box * 0.66f, box * 0.66f);
            }
            var label = row.Find("Label");
            if (label)
            {
                var l = (RectTransform)label;
                var gap = box + 16f;
                Portrait(label).Rect(l.anchorMin, l.anchorMax, l.pivot, new Vector2(gap, 0f), new Vector2(-gap, 0f)).Font(font);
                authTouched.Add(label);
            }
        }

        // Remember Me (left) and Forgot Password? (right) on one 24 pt row.
        private static void AuthOptions(Transform options)
        {
            AuthSize(options, AuthW, 48f);
            var remember = options.Find("SignIn_RememberMe_Toggle");
            if (remember)
            {
                AuthCheckRow(remember, 320f, 48f, 44f, AuthLabelFont);
                Portrait(remember).Rect(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), Vector2.zero, new Vector2(320f, 48f));
            }
            var forgot = options.Find("SignIn_ForgotPassword_Button");
            if (forgot)
            {
                Portrait(forgot).Rect(new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), Vector2.zero, new Vector2(320f, 48f));
                authTouched.Add(forgot);
                foreach (var t in forgot.GetComponentsInChildren<TMP_Text>(true)) AuthFont(t.transform, AuthLabelFont);
            }
        }

        // Desktop art has the label baked into a 768x104 sprite with a glow, which cannot take the
        // Figma mobile 338x48 shape. Portrait swaps in the 9-sliced gold sprite and shows the live label.
        private static void AuthPrimary(Transform button, Sprite primary)
        {
            AuthSize(button, AuthW, AuthButtonH);
            var image = button.GetComponent<Image>();
            var label = button.GetComponentInChildren<TMP_Text>(true);
            if (label) Portrait(label.transform).Font(32f).Show(ResponsiveElement.Visibility.PortraitOnly);

            if (!image || !image.sprite || image.sprite == primary) return;
            var swap = GetOrAdd<PortraitSpriteSwap>(button);
            swap.Setup(new[] { image }, new[] { new PortraitSpriteSwap.Pair { desktop = image.sprite, portrait = primary } }, Image.Type.Sliced);
            swap.enabled = false;
            EditorUtility.SetDirty(swap);
            button.GetComponent<ResponsiveElement>().PortraitOnlyBehaviours = new Behaviour[] { swap };
        }

        // Google and Facebook: side by side on desktop, stacked full width in the Figma mobile frame.
        private static void AuthSocials(Transform socials)
        {
            AuthSize(socials, AuthW, AuthSocialH * 2f + 40f);
            var y = 0f;
            foreach (var name in new[] { "SignIn_Google_Button", "SignIn_Facebook_Button" })
            {
                var b = socials.Find(name);
                if (!b) continue;
                Portrait(b).Rect(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(0f, y), new Vector2(AuthW, AuthSocialH)).Spacing(24f);
                authTouched.Add(b);
                y -= AuthSocialH + 40f;
                foreach (Transform c in b)
                {
                    if (!c.GetComponent<LayoutElement>()) continue;
                    if (c.GetComponent<TMP_Text>()) Portrait(c).LayoutElement(new Vector2(-1f, 44f), new Vector2(-1f, -1f)).Font(AuthLabelFont);
                    else Portrait(c).LayoutElement(new Vector2(40f, 40f), new Vector2(40f, 40f)).Rect(((RectTransform)c).anchorMin, ((RectTransform)c).anchorMax, ((RectTransform)c).pivot, Vector2.zero, new Vector2(40f, 40f));
                    authTouched.Add(c);
                }
            }
        }

        // Portrait size of t with its authored anchors / pivot / position (layout groups place it). -1 keeps an axis.
        private static P AuthSize(Transform t, float w, float h)
        {
            var rt = (RectTransform)t;
            authTouched.Add(t);
            return Portrait(t).Rect(rt.anchorMin, rt.anchorMax, rt.pivot, rt.anchoredPosition,
                new Vector2(w < 0f ? rt.sizeDelta.x : w, h < 0f ? rt.sizeDelta.y : h));
        }

        private static P AuthKeep(Transform t) => AuthSize(t, -1f, -1f);

        // ------------------------------------------------------------------ play-mode checks
        // Open the cards through the same buttons a player uses (header "Login", "Create an Account",
        // the card's main button with empty fields to show the validation messages).
        [MenuItem("ProDomino/Mobile/Debug/Auth - Open Login (Play mode)")]
        private static void DebugOpenLogin()
        {
            foreach (var m in Resources.FindObjectsOfTypeAll<MonoBehaviour>())
            {
                if (!m || m.GetType().Name != "OptionsUI" || !m.gameObject.scene.IsValid()) continue;
                var f = m.GetType().GetField("openAuthInterfaceButton", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                if (f?.GetValue(m) is Button b) { b.onClick.Invoke(); Debug.Log("AUTH_DEBUG: login opened"); return; }
            }
            Debug.LogWarning("AUTH_DEBUG: OptionsUI.openAuthInterfaceButton not found");
        }

        [MenuItem("ProDomino/Mobile/Debug/Auth - Open Register (Play mode)")]
        private static void DebugOpenRegister() => DebugClick("SignUp_Mail_Button");

        [MenuItem("ProDomino/Mobile/Debug/Auth - Press Login (Play mode)")]
        private static void DebugPressLogin() => DebugClick("SignIn_Button");

        [MenuItem("ProDomino/Mobile/Debug/Auth - Press Create Account (Play mode)")]
        private static void DebugPressCreate() => DebugClick("SignUp_Button");

        private static void DebugClick(string name)
        {
            foreach (var b in Resources.FindObjectsOfTypeAll<Button>())
            {
                if (!b || b.name != name || !b.gameObject.scene.IsValid() || !b.gameObject.activeInHierarchy) continue;
                var data = new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current) { button = UnityEngine.EventSystems.PointerEventData.InputButton.Left };
                UnityEngine.EventSystems.ExecuteEvents.Execute(b.gameObject, data, UnityEngine.EventSystems.ExecuteEvents.pointerClickHandler);
                Debug.Log("AUTH_DEBUG: clicked " + name);
                return;
            }
            Debug.LogWarning("AUTH_DEBUG: active button not found: " + name);
        }

        private static void AuthFont(Transform t, float size)
        {
            authTouched.Add(t);
            Portrait(t).Font(size);
        }
    }
}
