using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Capistrano
{
    /// <summary>
    /// Builds the ENTIRE UI at Play time (user request: scrap the editor-built UI and make
    /// it again from scratch). Runtime construction is deterministic and fully loggable —
    /// every section reports OK/FAILED with exact rect values in the console.
    ///
    /// Golden rules (learned from the editor-built saga):
    ///   1. Every UI GameObject is created WITH its RectTransform.
    ///   2. The Canvas is created with typeof(RectTransform) + typeof(Canvas) before anything else.
    ///   3. Sections are isolated; one failure can never remove the whole UI.
    ///
    /// Includes every requirement so far: framed hotbar (icons + 1/2/3 numbers) bottom-left,
    /// stamina bar above it, coins top-left, red shared-HP readout under the coins,
    /// status-effect countdown top-right, buff announce popup top-center, dot-less crosshair,
    /// Game Over / Win screens with Restart/Quit.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class RuntimeUIBuilder : MonoBehaviour
    {
        private void Awake()
        {
            BuildAll();
        }

        private void BuildAll()
        {
            // ---- RUNTIME NAVMESH BAKER: guaranteed to exist even when the scene's UIRuntime
            // predates the component (the user report: the rebake/links never ran because the
            // serialized UIRuntime lacked the new component until a one-click rebuild)
            if (FindFirstObjectByType<RuntimeNavMeshBaker>() == null)
            {
                GameObject bakerGo = new GameObject("NavMeshRebaker", typeof(RuntimeNavMeshBaker));
                Debug.Log("[Capistrano][UI] RuntimeNavMeshBaker created (guaranteed navmesh rebake + stair links).");
            }

            // ---- CANVAS (must exist with its RectTransform from creation)
            GameObject canvasGo = new GameObject("UICanvas", typeof(RectTransform), typeof(Canvas));
            Canvas canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();
            RectTransform canvasRect = canvasGo.GetComponent<RectTransform>();
            Debug.Log($"[Capistrano][UI] Canvas: renderMode={canvas.renderMode} rect={canvasRect.rect} anchoredPos={canvasRect.anchoredPosition} scale={canvasRect.localScale}");

            // ---- EVENT SYSTEM (plain GameObject is fine — no RectTransform needed)
            if (FindFirstObjectByType<EventSystem>() == null)
                new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));

            BuildSection("HUD (stamina/hotbar/coins/hp)", () => BuildHud(canvasGo.transform));
            BuildSection("Crosshair", () => BuildCrosshair(canvasGo.transform));
            BuildSection("Buff notifications", () => BuildBuffNotification(canvasGo.transform));
            BuildSection("End screens", () => BuildEndScreens(canvasGo.transform));
        }

        private static void BuildSection(string name, System.Action work)
        {
            try
            {
                work();
                Debug.Log($"[Capistrano][UI] section OK: {name}");
            }
            catch (System.Exception e)
            {
                Debug.LogError($"[Capistrano][UI] section FAILED: {name}\n{e}");
            }
        }

        // ---- tiny UI factory -------------------------------------------------------

        private static RectTransform UiNew(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        private static Image UiImage(Transform parent, string name, Color color)
        {
            RectTransform rect = UiNew(name, parent);
            Image img = rect.gameObject.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        private static TextMeshProUGUI UiText(Transform parent, string name, string text, float fontSize, Color color, TextAlignmentOptions alignment)
        {
            RectTransform rect = UiNew(name, parent);
            TextMeshProUGUI tmp = rect.gameObject.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.color = color;
            tmp.alignment = alignment;
            tmp.raycastTarget = false;
            return tmp;
        }

        private static void UiPlace(RectTransform rect, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
        {
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = pivot;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        private static void UiFill(RectTransform rect, float padding)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(padding, padding);
            rect.offsetMax = new Vector2(-padding, -padding);
        }

        // ---- HUD -------------------------------------------------------------------

        private void BuildHud(Transform canvas)
        {
            RectTransform hudRoot = UiNew("HUD", canvas);
            UiFill(hudRoot, 0f);
            HUDController hud = hudRoot.gameObject.AddComponent<HUDController>();

            // element 1: stamina bar (bottom-left, above the hotbar) with a bright frame
            Image staminaFrame = UiImage(hudRoot, "StaminaFrame", new Color(0.92f, 0.92f, 0.97f, 0.55f));
            UiPlace(staminaFrame.rectTransform, new Vector2(0.03f, 0.06f), new Vector2(0f, 0f), new Vector2(0f, 124f), new Vector2(292f, 36f));

            Image staminaBg = UiImage(hudRoot, "StaminaBG", new Color(0f, 0f, 0f, 0.85f));
            UiPlace(staminaBg.rectTransform, new Vector2(0.03f, 0.06f), new Vector2(0f, 0f), new Vector2(0f, 124f), new Vector2(280f, 26f));

            Image staminaFill = UiImage(staminaBg.transform, "Fill", new Color(0.3f, 0.85f, 0.35f, 1f));
            UiFill(staminaFill.rectTransform, 3f);
            staminaFill.type = Image.Type.Filled;
            staminaFill.fillMethod = Image.FillMethod.Horizontal;

            // element 2: hotbar — 3 framed slots bottom-left, icons inside, 1/2/3 on top
            Image[] slotBgs = new Image[3];
            TMP_Text[] slotLabels = new TMP_Text[3];
            Image[] slotIcons = new Image[3];
            for (int i = 0; i < 3; i++)
            {
                Vector2 slotPos = new Vector2(30f + i * 84f, 36f);

                Image frame = UiImage(hudRoot, "SlotFrame" + (i + 1), new Color(0.92f, 0.92f, 0.97f, 0.55f));
                UiPlace(frame.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 0f), slotPos, new Vector2(78f, 78f));

                Image slot = UiImage(hudRoot, "Slot" + (i + 1), new Color(0f, 0f, 0f, 0.8f));
                UiPlace(slot.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 0f), slotPos, new Vector2(70f, 70f));
                slotBgs[i] = slot;

                Image icon = UiImage(slot.transform, "Icon", Color.white);
                UiPlace(icon.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -5f), new Vector2(56f, 56f));
                icon.preserveAspect = true;
                icon.enabled = false;
                slotIcons[i] = icon;

                TextMeshProUGUI label = UiText(slot.transform, "Label", "", 15f, Color.white, TextAlignmentOptions.Bottom);
                label.rectTransform.anchorMin = new Vector2(0f, 0f);
                label.rectTransform.anchorMax = new Vector2(1f, 0.4f);
                label.rectTransform.offsetMin = new Vector2(4f, 3f);
                label.rectTransform.offsetMax = new Vector2(-4f, 0f);
                slotLabels[i] = label;

                TextMeshProUGUI number = UiText(slot.transform, "Number", (i + 1).ToString(), 17f,
                    new Color(1f, 1f, 1f, 0.9f), TextAlignmentOptions.Center);
                UiPlace(number.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 50f), new Vector2(40f, 22f));
            }

            // element 3: coin counter top-left, red shared-HP readout under it
            TextMeshProUGUI coinText = UiText(hudRoot, "CoinText", "0 / 20", 40f, new Color(1f, 0.9f, 0.4f), TextAlignmentOptions.Left);
            UiPlace(coinText.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(40f, -40f), new Vector2(320f, 60f));

            TextMeshProUGUI hpText = UiText(hudRoot, "HPText", "100 / 100", 34f, new Color(0.95f, 0.15f, 0.15f), TextAlignmentOptions.Left);
            UiPlace(hpText.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(40f, -108f), new Vector2(320f, 50f));

            // wire the controller directly (runtime — no serialization needed)
            hud.staminaFill = staminaFill;
            hud.slotBackgrounds = slotBgs;
            hud.slotLabels = slotLabels;
            hud.slotIcons = slotIcons;
            hud.swordIcon = ResolveIconSprite("Sword_Icon", "Icon_Sword"); // user-provided first
            hud.bowIcon = ResolveIconSprite("Bow_Icon", "Icon_Bow");
            hud.potionIcon = ResolveIconSprite("Potion_Icon", "Icon_Potion");
            hud.hpText = hpText;
            hud.coinText = coinText;

            Debug.Log($"[Capistrano][UI] HUD root: anchors=({hudRoot.anchorMin}..{hudRoot.anchorMax}) pos={hudRoot.anchoredPosition} size={hudRoot.sizeDelta} scale={hudRoot.localScale}");
            Debug.Log($"[Capistrano][UI] icons loaded: sword={(hud.swordIcon != null)} bow={(hud.bowIcon != null)} potion={(hud.potionIcon != null)}");
        }

        /// <summary>User-provided icon files win (user request); generated icons are the fallback.
        /// Loads BOTH as Sprite and, if the asset isn't imported as one, wraps the raw texture
        /// — so the icon shows regardless of import settings.</summary>
        private static Sprite ResolveIconSprite(string userIcon, string fallbackIcon)
        {
            Sprite user = Resources.Load<Sprite>($"Icons/{userIcon}");
            if (user == null)
            {
                Texture2D userTex = Resources.Load<Texture2D>($"Icons/{userIcon}");
                if (userTex != null) return Sprite.Create(userTex, new Rect(0, 0, userTex.width, userTex.height), new Vector2(0.5f, 0.5f), 100f);
            }
            else return user;

            Sprite fallback = Resources.Load<Sprite>($"Icons/{fallbackIcon}");
            if (fallback != null) return fallback;
            Texture2D fallbackTex = Resources.Load<Texture2D>($"Icons/{fallbackIcon}");
            if (fallbackTex != null) return Sprite.Create(fallbackTex, new Rect(0, 0, fallbackTex.width, fallbackTex.height), new Vector2(0.5f, 0.5f), 100f);
            return null;
        }

        // ---- crosshair ---------------------------------------------------------------

        private void BuildCrosshair(Transform canvas)
        {
            RectTransform root = UiNew("Crosshair", canvas);
            UiFill(root, 0f);

            Image barV = UiImage(root, "BarV", new Color(1f, 1f, 1f, 0.7f));
            UiPlace(barV.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(2f, 18f));

            Image barH = UiImage(root, "BarH", new Color(1f, 1f, 1f, 0.7f));
            UiPlace(barH.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(18f, 2f));
        }

        // ---- notifications -------------------------------------------------------------

        private void BuildBuffNotification(Transform canvas)
        {
            RectTransform root = UiNew("BuffNotification", canvas);
            UiFill(root, 0f);
            BuffNotificationUI notify = root.gameObject.AddComponent<BuffNotificationUI>();

            // announce popup — top-center on a dark backing, hidden until a pickup happens
            RectTransform announcePanel = UiNew("AnnouncePanel", root);
            UiPlace(announcePanel, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -50f), new Vector2(920f, 56f));
            Image announceBg = announcePanel.gameObject.AddComponent<Image>();
            announceBg.color = new Color(0f, 0f, 0f, 0.65f);
            announceBg.raycastTarget = false;
            announcePanel.gameObject.SetActive(false);

            TextMeshProUGUI announceText = UiText(announcePanel, "Text", "", 26f, Color.white, TextAlignmentOptions.Center);
            UiFill(announceText.rectTransform, 8f);

            // active effect countdown — top-right on a dark backing, hidden while empty
            RectTransform activePanel = UiNew("ActivePanel", root);
            UiPlace(activePanel, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-40f, -120f), new Vector2(620f, 260f));
            Image activeBg = activePanel.gameObject.AddComponent<Image>();
            activeBg.color = new Color(0f, 0f, 0f, 0.45f);
            activeBg.raycastTarget = false;
            activePanel.gameObject.SetActive(false);

            TextMeshProUGUI activeText = UiText(activePanel, "Text", "", 22f, new Color(1f, 0.95f, 0.6f), TextAlignmentOptions.TopRight);
            UiFill(activeText.rectTransform, 12f);

            notify.announceText = announceText;
            notify.announcePanel = announcePanel.gameObject;
            notify.activeEffectsText = activeText;
            notify.activePanel = activePanel.gameObject;
        }

        // ---- end screens -----------------------------------------------------------------

        private void BuildEndScreens(Transform canvas)
        {
            RectTransform root = UiNew("EndScreens", canvas);
            UiFill(root, 0f);
            EndScreensController screens = root.gameObject.AddComponent<EndScreensController>();

            screens.gameOverPanel = UiEndPanel(root, "GameOverPanel", new Color(0.35f, 0f, 0f, 0.9f), "GAME OVER");
            screens.winPanel = UiEndPanel(root, "WinPanel", new Color(0f, 0.3f, 0.12f, 0.9f), "YOU WIN — ALL 20 COINS COLLECTED!");

            Button[] gameOverButtons = PanelButtonsOf(screens.gameOverPanel);
            screens.gameOverRestart = gameOverButtons[0];
            screens.gameOverQuit = gameOverButtons[1];

            Button[] winButtons = PanelButtonsOf(screens.winPanel);
            screens.winRestart = winButtons[0];
            screens.winQuit = winButtons[1];
        }

        private GameObject UiEndPanel(Transform parent, string name, Color color, string title)
        {
            RectTransform panel = UiNew(name, parent);
            UiFill(panel, 0f);
            Image bg = panel.gameObject.AddComponent<Image>();
            bg.color = color;
            bg.raycastTarget = true; // blocks clicks to the world behind the screen
            panel.gameObject.SetActive(false);

            TextMeshProUGUI titleText = UiText(panel, "Title", title, 80f, Color.white, TextAlignmentOptions.Center);
            UiPlace(titleText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 120f), new Vector2(1400f, 140f));

            UiButton(panel, "RestartButton", "Restart", new Vector2(0f, -160f));
            UiButton(panel, "QuitButton", "Quit", new Vector2(0f, -240f));
            return panel.gameObject;
        }

        private Button[] PanelButtonsOf(GameObject panel)
        {
            Button[] found = panel.GetComponentsInChildren<Button>(true);
            // order: Restart first, Quit second (creation order)
            return new[] { found[0], found[1] };
        }

        private Button UiButton(Transform parent, string name, string label, Vector2 position)
        {
            RectTransform rect = UiNew(name, parent);
            UiPlace(rect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), position, new Vector2(260f, 60f));
            Image img = rect.gameObject.AddComponent<Image>();
            img.color = new Color(0.25f, 0.25f, 0.28f, 0.95f);
            Button button = rect.gameObject.AddComponent<Button>();

            TextMeshProUGUI text = UiText(rect, "Label", label, 28f, Color.white, TextAlignmentOptions.Center);
            UiFill(text.rectTransform, 6f);
            return button;
        }
    }
}
