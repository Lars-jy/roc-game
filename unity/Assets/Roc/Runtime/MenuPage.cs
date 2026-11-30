using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Roc
{
    public sealed class MenuPage : RocPage
    {
        const string MusicCreditsText =
            "Darkest Child — Kevin MacLeod (incompetech.com)，依据 CC BY 4.0 许可使用。4月、5月使用放慢、降低音调及音量的版本。\n\n" +
            "以下配乐由 Scott Buckley 创作，依据 CC BY 4.0 许可使用：\n" +
            "• Intervention · No Piano Melody\n" +
            "• In Search Of Solitude\n" +
            "• Signal to Noise · No Piano Melody\n" +
            "• The Weight of Air — Anabasis I\n" +
            "• The Weight of Air — Katabasis I\n" +
            "• The Long Dark\n\n" +
            "游戏中对播放音量、速度、音调、淡入淡出与循环播放作了适配。结尾保留制作时提供的原音轨。";

        [SerializeField] Image coverComposite;
        [SerializeField] Button start;
        [SerializeField] Button resume;
        [SerializeField] Button author;
        [SerializeField] Button settings;
        [SerializeField] Button closeSettings;
        [SerializeField] Button returnSettings;
        [SerializeField] Button closeAuthor;
        [SerializeField] Button returnAuthor;
        [SerializeField] Button fullscreen;
        [SerializeField] Button mute;
        [SerializeField] Slider music;
        [SerializeField] Slider voice;
        [SerializeField] Slider effects;
        [SerializeField] Text musicPercent;
        [SerializeField] Text voicePercent;
        [SerializeField] Text effectsPercent;
        [SerializeField] RectTransform settingsPanel;
        [SerializeField] RectTransform authorPanel;
        [SerializeField] RectTransform locked;
        [SerializeField] ScrollRect authorScroll;
        [SerializeField] Text authorBody;
        [SerializeField] Image[] underlines;

        Material coverMaterial;
        Vector2 point = new Vector2(.5f, .5f);
        Vector2 targetPoint = new Vector2(.5f, .5f);
        float lightStrength;
        float targetLight;
        float glassNear;
        float targetGlass;
        int hoveredIndex = 0;

        public void BuildLayout()
        {
            RocUi.Panel(transform, "基底", RocUi.Ink, Vector2.zero, Vector2.one);
            var art = RocUi.Rect(transform, "封面艺术层", Vector2.zero, Vector2.one);
            var fit = art.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fit.aspectRatio = 1672f / 941f;

            coverComposite = RocUi.Picture(art, "背景与人物", "branding/cover/illustration", Vector2.zero, Vector2.one, false);
            var redBrush = RocUi.Picture(art, "红色笔触", "branding/prism-v4/red-brush-crisp", Vector2.zero, Vector2.one, false);
            redBrush.color = new Color(1f, 1f, 1f, .68f);
            RocUi.Picture(art, "红色弧线", "branding/prism-v6/crime-red-accent", Vector2.zero, Vector2.one, false);
            var lettering = RocUi.Picture(art, "英文标题与中文副标题", "branding/cover/lettering", Vector2.zero, Vector2.one, false);
            if (!lettering.sprite)
                RocUi.Text(transform, "R.O.C 标题", "REQUIEM OF CRIME\n罪案之歌", 67, RocUi.Gold,
                    new Vector2(.035f, .50f), new Vector2(.38f, .89f));

            var menu = RocUi.Rect(transform, "封面选项", new Vector2(.0825f, .156f), new Vector2(.3285f, .461f));
            underlines = new Image[4];
            start = Item(menu, "开始游戏", .75f, 0);
            resume = Item(menu, "继续游戏", .50f, 1);
            author = Item(menu, "作者的话", .25f, 2);
            settings = Item(menu, "设置", .00f, 3);
            BuildSettings();
            BuildAuthor();
        }

        public void SetGlass(Material material)
        {
            if (coverComposite) coverComposite.material = material;
        }

        Button Item(Transform parent, string caption, float y, int index)
        {
            var button = RocUi.StyledButton(parent, caption, caption, 33, new Vector2(0, y), new Vector2(1, y + .24f), null, new Color32(212, 196, 174, 255));
            button.image.color = new Color(0f, 0f, 0f, .01f);
            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = Color.white;
            colors.pressedColor = Color.white;
            colors.disabledColor = new Color(1f, 1f, 1f, .36f);
            button.colors = colors;
            var label = button.GetComponentInChildren<Text>();
            if (label)
            {
                var shadow = label.gameObject.AddComponent<Shadow>();
                shadow.effectColor = new Color(0f, 0f, 0f, .92f);
                shadow.effectDistance = new Vector2(0f, -2f);
            }
            var line = RocUi.Picture(button.transform, "暗红色强调线", "UI/red-underline", new Vector2(.16f, .02f), new Vector2(.84f, .075f), false);
            line.color = new Color(1f, 1f, 1f, index == 0 ? 1f : 0f);
            underlines[index] = line;
            return button;
        }

        RectTransform BuildDialog(string name, string title, float x0, float x1, float y0, float y1, out Button close, out Button returnButton)
        {
            var scrim = RocUi.Panel(transform, name, new Color(.02f, .018f, .018f, .78f), Vector2.zero, Vector2.one);
            scrim.raycastTarget = true;
            var panel = RocUi.Sliced(scrim.transform, "正文面板", "dialog-dark", Color.white, new Vector2(x0, y0), new Vector2(x1, y1));
            panel.raycastTarget = true;
            // Short crimson top-left accent matching unlocked.png / chapter-shell.css (.entry-panel::before)
            RocUi.Panel(panel.transform, "红色页首", RocUi.Red, new Vector2(.045f, .995f), new Vector2(.135f, 1f));
            RocUi.Text(panel.transform, "标题", title, 32, new Color32(234, 217, 188, 255), new Vector2(.06f, .86f),
                new Vector2(.78f, .96f), TextAnchor.MiddleLeft);
            close = RocUi.StyledButton(panel.transform, "关闭", "×", 34, new Vector2(.89f, .88f), new Vector2(.97f, .97f), null, new Color32(174, 158, 137, 255));
            returnButton = RocUi.StyledButton(panel.transform, "返回", "返回", 22, new Vector2(.76f, .048f), new Vector2(.94f, .128f), "btn-dark", new Color32(218, 198, 166, 255));
            return scrim.rectTransform;
        }

        void BuildSettings()
        {
            settingsPanel = BuildDialog("设置", "设置", .30f, .70f, .10f, .90f, out closeSettings, out returnSettings);
            var inner = settingsPanel.Find("正文面板");
            music = AudioSlider(inner, "背景音乐", .75f, out musicPercent);
            voice = AudioSlider(inner, "人物对白", .64f, out voicePercent);
            effects = AudioSlider(inner, "音效", .53f, out effectsPercent);
            mute = RocUi.StyledButton(inner, "静音", "静音", 22, new Vector2(.07f, .42f), new Vector2(.45f, .495f), "btn-dark", new Color32(218, 198, 166, 255));
            fullscreen = RocUi.StyledButton(inner, "全屏", "全屏", 22, new Vector2(.55f, .42f), new Vector2(.93f, .495f), "btn-dark", new Color32(218, 198, 166, 255));

            RocUi.Panel(inner, "鸣谢分割线", new Color32(113, 96, 79, 130), new Vector2(.07f, .392f), new Vector2(.93f, .395f));
            RocUi.Text(inner, "音乐鸣谢标题", "音乐鸣谢", 20, new Color32(212, 196, 170, 255), new Vector2(.07f, .34f), new Vector2(.50f, .388f), TextAnchor.MiddleLeft);
            var creditsView = RocUi.Rect(inner, "鸣谢滚动区", new Vector2(.07f, .145f), new Vector2(.93f, .335f));
            creditsView.gameObject.AddComponent<RectMask2D>();
            var hit = RocUi.Panel(creditsView, "鸣谢区域", new Color(0f, 0f, 0f, .16f), Vector2.zero, Vector2.one);
            hit.raycastTarget = true;
            var scroll = creditsView.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = creditsView;
            scroll.horizontal = false;
            scroll.scrollSensitivity = 28f;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            var creditsBody = RocUi.Text(creditsView, "音乐鸣谢正文", MusicCreditsText, 17, new Color32(194, 178, 154, 255),
                new Vector2(.02f, 1f), new Vector2(.98f, 1f), TextAnchor.UpperLeft);
            creditsBody.rectTransform.pivot = new Vector2(.5f, 1f);
            creditsBody.verticalOverflow = VerticalWrapMode.Overflow;
            creditsBody.lineSpacing = 1.24f;
            var fitter = creditsBody.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.content = creditsBody.rectTransform;

            settingsPanel.gameObject.SetActive(false);
        }

        Slider AudioSlider(Transform parent, string label, float y, out Text percentLabel)
        {
            RocUi.Text(parent, label + "名称", label, 22, new Color32(213, 196, 169, 255),
                new Vector2(.07f, y - .01f), new Vector2(.30f, y + .065f), TextAnchor.MiddleLeft);
            var track = RocUi.Rect(parent, label, new Vector2(.31f, y), new Vector2(.79f, y + .05f));
            var back = RocUi.Panel(track, "滑轨", new Color32(76, 64, 54, 255), new Vector2(0, .42f), new Vector2(1, .58f));
            back.raycastTarget = true;
            var fill = RocUi.Panel(back.transform, "已调节", RocUi.Red, Vector2.zero, Vector2.one);
            var handleArea = RocUi.Rect(track, "滑块范围", Vector2.zero, Vector2.one);
            var handle = RocUi.Picture(handleArea, "滑块", "UI/pin-red", new Vector2(0, .5f), new Vector2(0, .5f), true);
            handle.rectTransform.sizeDelta = new Vector2(22, 22);
            handle.raycastTarget = true;
            var slider = track.gameObject.AddComponent<Slider>();
            slider.fillRect = fill.rectTransform;
            slider.handleRect = handle.rectTransform;
            slider.targetGraphic = handle;
            slider.maxValue = 1f;
            percentLabel = RocUi.Text(parent, label + "数值", "100%", 20, new Color32(173, 155, 131, 255),
                new Vector2(.81f, y - .01f), new Vector2(.93f, y + .065f), TextAnchor.MiddleRight);
            return slider;
        }

        void BuildAuthor()
        {
            // Exact proportions matching unlocked.png (.author-panel width: min(780px, 92vw))
            authorPanel = BuildDialog("作者的话", "作者的话", .23f, .77f, .10f, .90f, out closeAuthor, out returnAuthor);
            var inner = authorPanel.Find("正文面板");
            var view = RocUi.Rect(inner, "滚动内容", new Vector2(.06f, .155f), new Vector2(.94f, .83f));
            view.gameObject.AddComponent<RectMask2D>();
            var surface = RocUi.Panel(view, "交互区域", Color.clear, Vector2.zero, Vector2.one);
            surface.raycastTarget = true;
            authorScroll = view.gameObject.AddComponent<ScrollRect>();
            authorScroll.viewport = view;
            authorScroll.horizontal = false;
            authorScroll.scrollSensitivity = 27;
            authorScroll.movementType = ScrollRect.MovementType.Clamped;
            authorBody = RocUi.Text(view, "作者正文", "", 22, new Color32(199, 186, 165, 255),
                new Vector2(0, 1), new Vector2(1, 1), TextAnchor.UpperLeft);
            authorBody.rectTransform.pivot = new Vector2(.5f, 1);
            authorBody.verticalOverflow = VerticalWrapMode.Overflow;
            authorBody.lineSpacing = 1.42f;
            var fit = authorBody.gameObject.AddComponent<ContentSizeFitter>();
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            authorScroll.content = authorBody.rectTransform;

            locked = RocUi.Rect(inner, "锁定罩层", new Vector2(.06f, .155f), new Vector2(.94f, .83f));
            for (int i = 0; i < 9; i++)
            {
                var y = .86f - i * .08f;
                RocUi.Panel(locked, "模糊段落 " + (i + 1), new Color(1, .89f, .74f, .047f),
                    new Vector2(.03f, y), new Vector2(i == 4 ? .73f : .98f, y + .016f));
            }
            RocUi.Text(locked, "锁", "🔒", 42, RocUi.Gold, new Vector2(.42f, .49f), new Vector2(.58f, .67f));
            RocUi.Text(locked, "解锁任务", "通关显示", 26, new Color32(234, 215, 182, 255), new Vector2(.27f, .36f), new Vector2(.73f, .49f));
            authorPanel.gameObject.SetActive(false);
        }

        void Awake()
        {
            if (coverComposite && coverComposite.material && coverComposite.material.HasProperty("_Light"))
            {
                coverMaterial = Instantiate(coverComposite.material);
                coverComposite.material = coverMaterial;
                BindCoverTexture("_ExpressionsTex", "branding/cover/expressions");
                BindCoverTexture("_WarmMaskTex", "branding/prism-v6/warm-face-regions");
                BindCoverTexture("_FangMaskTex", "branding/prism-v6/fang-mouth-region");
                BindCoverTexture("_ShadowAlphaTex", "branding/cover/shadow-alpha");
                BindCoverTexture("_GlassScopeTex", "branding/prism-v5/glass-light-scope");
            }
            start.onClick.AddListener(() => Game.StartNew());
            resume.onClick.AddListener(() => Game.Resume());
            author.onClick.AddListener(OpenAuthor);
            settings.onClick.AddListener(OpenSettings);
            closeAuthor.onClick.AddListener(() => authorPanel.gameObject.SetActive(false));
            if (returnAuthor) returnAuthor.onClick.AddListener(() => authorPanel.gameObject.SetActive(false));
            closeSettings.onClick.AddListener(() => settingsPanel.gameObject.SetActive(false));
            if (returnSettings) returnSettings.onClick.AddListener(() => settingsPanel.gameObject.SetActive(false));
            fullscreen.onClick.AddListener(ToggleFullscreen);
            mute.onClick.AddListener(() => { Game.Settings.mute = !Game.Settings.mute; UpdateMute(); Game.SaveSettings(); });
            music.onValueChanged.AddListener(value => { Game.Settings.music = value; UpdatePercents(); Game.SaveSettings(); });
            voice.onValueChanged.AddListener(value => { Game.Settings.voice = value; UpdatePercents(); Game.SaveSettings(); });
            effects.onValueChanged.AddListener(value => { Game.Settings.effects = value; UpdatePercents(); Game.SaveSettings(); });

            HookHover(start, 0);
            HookHover(resume, 1);
            HookHover(author, 2);
            HookHover(settings, 3);
        }

        void BindCoverTexture(string property, string resourcePath)
        {
            if (!coverMaterial || !coverMaterial.HasProperty(property)) return;
            var sprite = RocUi.Sprite(resourcePath);
            if (sprite && sprite.texture) coverMaterial.SetTexture(property, sprite.texture);
        }

        void HookHover(Button button, int index)
        {
            if (!button) return;
            var trigger = button.gameObject.GetComponent<EventTrigger>() ?? button.gameObject.AddComponent<EventTrigger>();
            var enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
            enter.callback.AddListener(_ => { if (button.interactable) SetMenuHighlight(index); });
            trigger.triggers.Add(enter);
        }

        void SetMenuHighlight(int index)
        {
            hoveredIndex = index;
            var buttons = new[] { start, resume, author, settings };
            for (int i = 0; i < buttons.Length; i++)
            {
                bool interactable = buttons[i] && buttons[i].interactable;
                bool active = i == hoveredIndex && interactable;
                var label = buttons[i] ? buttons[i].GetComponentInChildren<Text>() : null;
                if (label)
                {
                    label.color = !interactable ? new Color32(150, 140, 126, 130) :
                        active ? new Color32(245, 225, 192, 255) : new Color32(212, 196, 174, 255);
                }
                if (underlines != null && i < underlines.Length && underlines[i])
                    underlines[i].color = new Color(1f, 1f, 1f, active ? 1f : 0f);
            }
        }

        public override void Shown()
        {
            resume.interactable = Game.HasSave;
            authorPanel.gameObject.SetActive(false);
            settingsPanel.gameObject.SetActive(false);
            SetMenuHighlight(Game.HasSave ? 1 : 0);
        }

        void OpenAuthor()
        {
            bool allowed = Game.State.authorUnlocked;
            authorScroll.gameObject.SetActive(allowed);
            locked.gameObject.SetActive(!allowed);
            authorPanel.gameObject.SetActive(true);
            if (!allowed) return;
            var script = Resources.Load<TextAsset>("Roc/Data/Author");
            authorBody.text = script ? script.text : "";
            Canvas.ForceUpdateCanvases();
            authorScroll.verticalNormalizedPosition = 1;
        }

        void OpenSettings()
        {
            settingsPanel.gameObject.SetActive(true);
            fullscreen.gameObject.SetActive(!Application.isMobilePlatform);
            UpdateFullscreenLabel();
            music.SetValueWithoutNotify(Game.Settings.music);
            voice.SetValueWithoutNotify(Game.Settings.voice);
            effects.SetValueWithoutNotify(Game.Settings.effects);
            UpdatePercents();
            UpdateMute();
        }

        void ToggleFullscreen()
        {
            Screen.fullScreen = !Screen.fullScreen;
            UpdateFullscreenLabel();
        }

        void UpdateFullscreenLabel()
        {
            var label = fullscreen ? fullscreen.GetComponentInChildren<Text>() : null;
            if (label) label.text = Screen.fullScreen ? "窗口" : "全屏";
        }

        void UpdatePercents()
        {
            if (musicPercent) musicPercent.text = Mathf.RoundToInt(Game.Settings.music * 100f) + "%";
            if (voicePercent) voicePercent.text = Mathf.RoundToInt(Game.Settings.voice * 100f) + "%";
            if (effectsPercent) effectsPercent.text = Mathf.RoundToInt(Game.Settings.effects * 100f) + "%";
        }

        void UpdateMute() => mute.GetComponentInChildren<Text>().text = Game.Settings.mute ? "取消静音" : "静音";

        static Vector4 ProjectShadow(float mouseX, float mouseY, float strength, float headX, float headY, float chestX, float chestY, float anchorX, float anchorY, float maxOpacity)
        {
            if (strength <= 0.001f) return Vector4.zero;
            float hx = (mouseX - headX) / 290f, hy = (mouseY - headY) / 270f;
            float tx = (mouseX - chestX) / 310f, ty = (mouseY - chestY) / 290f;
            float focus = Mathf.Max(Mathf.Exp(-hx * hx - hy * hy), .82f * Mathf.Exp(-tx * tx - ty * ty));
            float dx = anchorX - mouseX, dy = anchorY - mouseY;
            float scale = 46f / Mathf.Sqrt(dx * dx + dy * dy + 180f * 180f);
            return new Vector4((dx * scale) / 1672f, (dy * scale) / 941f, maxOpacity * strength * focus, 0f);
        }

        void Update()
        {
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (settingsPanel.gameObject.activeSelf) settingsPanel.gameObject.SetActive(false);
                else if (authorPanel.gameObject.activeSelf) authorPanel.gameObject.SetActive(false);
            }
            if (!coverMaterial || !coverComposite) return;
            bool dialogOpen = settingsPanel.gameObject.activeSelf || authorPanel.gameObject.activeSelf;
            if (dialogOpen)
            {
                targetLight = 0f;
                targetGlass = 0f;
            }
            else if (Input.touchCount > 0 || (Input.mousePosition.x >= 0 && Input.mousePosition.x <= Screen.width && Input.mousePosition.y >= 0 && Input.mousePosition.y <= Screen.height))
            {
                Vector2 screen = Input.touchCount > 0 ? Input.GetTouch(0).position : (Vector2)Input.mousePosition;
                if (RectTransformUtility.ScreenPointToLocalPointInRectangle(coverComposite.rectTransform, screen, null, out var local))
                {
                    var rect = coverComposite.rectTransform.rect;
                    targetPoint = new Vector2(Mathf.Clamp01((local.x - rect.xMin) / rect.width), Mathf.Clamp01((local.y - rect.yMin) / rect.height));
                    targetLight = 1f;
                    float topY = 1f - targetPoint.y;
                    targetGlass = Mathf.SmoothStep(0.32f, 0.48f, targetPoint.x) * (1f - Mathf.SmoothStep(0.78f, 0.90f, topY));
                }
            }
            else
            {
                targetLight = 0f;
                targetGlass = 0f;
            }

            float k = 1f - Mathf.Exp(-14f * Time.unscaledDeltaTime);
            point = Vector2.Lerp(point, targetPoint, k);
            lightStrength = Mathf.Lerp(lightStrength, targetLight, k);
            glassNear = Mathf.Lerp(glassNear, targetGlass, k);
            coverMaterial.SetVector("_Light", new Vector4(point.x, point.y, lightStrength, glassNear));

            float mouseX = point.x * 1672f;
            float mouseY = (1f - point.y) * 941f;
            float shadowStrength = lightStrength * glassNear;
            coverMaterial.SetVector("_SnakeShadow", ProjectShadow(mouseX, mouseY, shadowStrength, 810, 150, 790, 405, 800, 315, .42f));
            coverMaterial.SetVector("_SheepShadow", ProjectShadow(mouseX, mouseY, shadowStrength, 1165, 285, 1100, 530, 1135, 420, .40f));
            coverMaterial.SetVector("_RabbitShadow", ProjectShadow(mouseX, mouseY, shadowStrength, 1490, 395, 1465, 570, 1475, 480, .36f));
        }

        void OnDestroy()
        {
            if (coverMaterial) Destroy(coverMaterial);
        }
    }
}
