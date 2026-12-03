using System.Collections;
using Rivals.Characters;
using Rivals.UI;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using DeviceScreen = UnityEngine.Device.Screen;

namespace Rivals.Harbor
{
    public sealed class HarborMenu : MonoBehaviour
    {
        public const string HarborScene = "Assets/Scenes/MainMenu.unity";
        public const string BattleScene = "Assets/Scenes/SampleScene.unity";
        public const string RosterScene = "Assets/Scenes/Pirate Roster Preview.unity";

        [SerializeField] private RectTransform safeRoot, title, actions, settingsPanel, chartPanel, questPanel;
        [SerializeField] private RawImage painting;
        [SerializeField] private GameObject home, settings, chart, quests;
        [SerializeField] private Button endless, roster, openSettings, closeSettings;
        [SerializeField] private Button openChart, closeChart, openQuests, closeQuests;
        [SerializeField] private Slider music, sfx, ambience;
        [SerializeField] private Text musicValue, sfxValue, ambienceValue;
        [SerializeField] private Toggle reduceMotion;
        [SerializeField] private CanvasGroup fade;
        [SerializeField] private new VoyageAudio audio;

        private static readonly int Motion = Shader.PropertyToID("_Motion");
        private Material backdrop;
        private Vector2Int lastSize;
        private Rect lastSafe;
        private bool loading;
        [SerializeField] private Button map, fieldGuide;
        [SerializeField] private RectTransform renownBanner;
        [SerializeField] private Text renownValue, voyageCaption, voyageDetails, endlessDetails;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void SetMobileFrameRate()
        {
            if (Application.isMobilePlatform) Application.targetFrameRate = 60;
        }

        private void Start()
        {
            Time.timeScale = 1;
            fade.alpha = 1;
            backdrop = new Material(painting.material);
            painting.material = backdrop;
            endless.onClick.AddListener(() => BeginVoyage(null));
            roster.onClick.AddListener(() => OpenRoster(false));
            openSettings.onClick.AddListener(OpenSettings);
            closeSettings.onClick.AddListener(CloseSettings);
            openChart.onClick.AddListener(() =>
            {
                if (VoyageProgress.Cleared >= VoyageCampaign.Count) OpenPanel(chart);
                else BeginVoyage(VoyageCampaign.Get(VoyageProgress.Unlocked));
            });
            if (!map || !fieldGuide || !voyageCaption) BuildHomeLayout();
            BuildPrivacyButton();
            map.onClick.AddListener(() => OpenPanel(chart));
            fieldGuide.onClick.AddListener(() => OpenRoster(true));
            RefreshHomeProgress();
            closeChart.onClick.AddListener(() => ClosePanel(chart));
            openQuests.onClick.AddListener(() => OpenPanel(quests));
            closeQuests.onClick.AddListener(() => ClosePanel(quests));
            music.onValueChanged.AddListener(VoyageSettings.SetMusic);
            sfx.onValueChanged.AddListener(VoyageSettings.SetEffects);
            ambience.onValueChanged.AddListener(VoyageSettings.SetAmbience);
            reduceMotion.onValueChanged.AddListener(value => { VoyageSettings.SetReducedMotion(value); audio.Click(); });
            VoyageSettings.Changed += ApplySettings;
            ApplySettings();
            ApplyLayout();
            StartCoroutine(Fade(0));
        }

        private void OnDestroy()
        {
            VoyageSettings.Changed -= ApplySettings;
            if (backdrop != null) Destroy(backdrop);
        }

        private void OnApplicationPause(bool value)
        {
            if (value) VoyageSettings.Save();
        }

        private void OpenSettings() => OpenPanel(settings);

        private void BuildHomeLayout()
        {
            var font = openChart.GetComponentInChildren<Text>().font;
            map = Instantiate(openQuests, actions);
            map.name = "Chart";
            fieldGuide = Instantiate(openQuests, actions);
            fieldGuide.name = "How to Play";
            var ornament = actions.Find("Heading ornament");
            if (ornament) ornament.gameObject.SetActive(false);

            StyleShortcut(map, "Chart", 0);
            StyleShortcut(openQuests, "Quests", 1);
            StyleShortcut(roster, "Crew", 2);
            StyleShortcut(fieldGuide, "How to Play", 3);
            StyleShortcut(openSettings, "Settings", 4);

            voyageCaption = openChart.GetComponentInChildren<Text>();
            voyageDetails = StyleMode(openChart, "Start Voyage", $"Campaign  ·  {VoyageCampaign.Seas[0].Name}", true);
            endlessDetails = StyleMode(endless, "Endless Defense", "Survive escalating waves", false);

            renownBanner = RivalsUiTheme.Box("Renown Banner", actions, 0, 0, 1, 1);
            RivalsUiTheme.Plate(renownBanner);
            RivalsUiTheme.Symbol(renownBanner, 5, .06f, .19f, .27f, .81f);
            renownValue = RivalsUiTheme.Label(RivalsUiTheme.Box("Renown", renownBanner, .30f, .12f, .95f, .90f),
                font, "0 Renown", 30, RivalsUiTheme.Cream, TextAnchor.MiddleLeft);

            foreach (var panel in new[] { settingsPanel, chartPanel, questPanel })
            {
                RivalsUiTheme.Plate(panel);
                foreach (var button in panel.GetComponentsInChildren<Button>(true))
                    RivalsUiTheme.StyleButton(button, button == closeSettings);
                foreach (var label in panel.GetComponentsInChildren<Text>(true))
                    if (label.gameObject.name is "Heading" or "Chart Heading" or "Quest Heading" or "Sea Name")
                        RivalsUiTheme.UseDisplay(label);
            }

            RivalsUiTheme.Plate((RectTransform)reduceMotion.targetGraphic.transform).raycastTarget = true;
            RivalsUiTheme.Plate((RectTransform)reduceMotion.graphic.transform, true);
            var seaFrame = chartPanel.GetComponentsInChildren<Image>(true);
            foreach (var frame in seaFrame)
                if (frame.name == "Sea Painting Frame") RivalsUiTheme.Plate(frame.rectTransform);
        }

        // Shares the Settings panel's last row with "Done": Privacy Policy on the left, Done on the right.
        private void BuildPrivacyButton()
        {
            if (settingsPanel.Find("Privacy Policy")) return;
            var privacy = Instantiate(closeSettings, settingsPanel);
            privacy.name = "Privacy Policy";
            privacy.onClick = new Button.ButtonClickedEvent();
            privacy.onClick.AddListener(() =>
            {
                audio.Click();
                Application.OpenURL(PrivacyPolicyUrl);
            });
            RivalsUiTheme.StyleButton(privacy);
            var label = privacy.GetComponentInChildren<Text>();
            label.text = "Privacy Policy";
            label.color = RivalsUiTheme.Cream;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 10;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            var done = (RectTransform)closeSettings.transform;
            float bottom = done.anchorMin.y, top = done.anchorMax.y;
            Place((RectTransform)privacy.transform, .08f, bottom, .49f, top);
            Place(done, .51f, bottom, .92f, top);
        }

        public const string PrivacyPolicyUrl = "https://sites.google.com/view/rivalsofthesevenseas-pp/home";

        private static void StyleShortcut(Button button, string caption, int symbol)
        {
            RivalsUiTheme.StyleButton(button);
            var label = button.GetComponentInChildren<Text>();
            label.text = caption;
            label.color = RivalsUiTheme.Cream;
            label.resizeTextMaxSize = 32;
            label.resizeTextMinSize = 10;
            label.resizeTextForBestFit = true;
            // Wrap so best-fit can shrink long captions ("How to Play") inside the tile instead of spilling past it.
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Truncate;
            label.raycastTarget = false;
            RivalsUiTheme.UseDisplay(label);
            Place(label.rectTransform, .04f, .09f, .96f, .38f);
            RivalsUiTheme.Symbol(button.transform, symbol, .14f, .37f, .86f, .94f);
        }

        private static Text StyleMode(Button button, string caption, string detail, bool primary)
        {
            RivalsUiTheme.StyleButton(button, primary);
            var label = button.GetComponentInChildren<Text>();
            var body = label.font;
            label.text = caption;
            label.color = primary ? RivalsUiTheme.Ink : RivalsUiTheme.Cream;
            label.resizeTextMaxSize = 62;
            label.raycastTarget = false;
            RivalsUiTheme.UseDisplay(label);
            Place(label.rectTransform, .06f, .32f, .94f, .91f);
            return RivalsUiTheme.Label(RivalsUiTheme.Box("Mode Details", button.transform, .05f, .08f, .95f, .37f),
                body, detail, 25, primary ? RivalsUiTheme.Ink : RivalsUiTheme.Pale);
        }

        private void RefreshHomeProgress()
        {
            var next = VoyageCampaign.Get(VoyageProgress.Unlocked);
            bool complete = VoyageProgress.Cleared >= VoyageCampaign.Count;
            voyageCaption.text = complete ? "Seven Seas" : VoyageProgress.Cleared > 0 ? "Continue Voyage" : "Start Voyage";
            voyageDetails.text = complete ? "Revisit your cleared missions" :
                $"Mission {next.Index + 1}/{VoyageCampaign.Count}  ·  {next.Name}";
            endlessDetails.text = VoyageProgress.BestWave > 0 ? $"Best wave  ·  {VoyageProgress.BestWave}" : "Survive escalating waves";
            RefreshRenown();
        }

        private void RefreshRenown() => renownValue.text = $"{VoyageProgress.Renown:N0} Renown";

        private void OpenRoster(bool guide)
        {
            PirateRosterPreview.OpenGuideNext(guide);
            Travel(RosterScene);
        }

        private void CloseSettings()
        {
            VoyageSettings.Save();
            ClosePanel(settings);
        }

        private void OpenPanel(GameObject panel)
        {
            audio.Click();
            home.SetActive(false);
            panel.SetActive(true);
        }

        private void ClosePanel(GameObject panel)
        {
            audio.Click();
            panel.SetActive(false);
            home.SetActive(true);
            RefreshRenown();
        }

        public void BeginVoyage(VoyageMission mission)
        {
            if (loading || (mission != null && !VoyageProgress.IsOpen(mission.Index))) return;
            VoyageCampaign.Select(mission);
            Travel(BattleScene);
        }

        private void Travel(string scene)
        {
            if (loading) return;
            loading = true;
            audio.Click();
            VoyageSettings.Save();
            StartCoroutine(Load(scene));
        }

        private IEnumerator Load(string scene)
        {
            var operation = SceneManager.LoadSceneAsync(scene, LoadSceneMode.Single);
            if (operation != null) operation.allowSceneActivation = false;
            yield return Fade(1);
            if (operation != null) operation.allowSceneActivation = true;
        }

        private IEnumerator Fade(float target)
        {
            fade.blocksRaycasts = true;
            float start = fade.alpha;
            float duration = VoyageSettings.ReducedMotion ? .08f : .31f;
            for (float t = 0; t < duration; t += Time.unscaledDeltaTime)
            {
                fade.alpha = Mathf.Lerp(start, target, Mathf.SmoothStep(0, 1, t / duration));
                yield return null;
            }
            fade.alpha = target;
            fade.blocksRaycasts = target > 0;
        }

        private void ApplySettings()
        {
            music.SetValueWithoutNotify(VoyageSettings.Music);
            sfx.SetValueWithoutNotify(VoyageSettings.Effects);
            ambience.SetValueWithoutNotify(VoyageSettings.Ambience);
            reduceMotion.SetIsOnWithoutNotify(VoyageSettings.ReducedMotion);
            var motionLabel = reduceMotion.GetComponentInChildren<Text>(true);
            if (motionLabel != null)
            {
                motionLabel.text = VoyageSettings.ReducedMotion ? "ON" : "OFF";
                motionLabel.color = VoyageSettings.ReducedMotion ? new Color32(11, 23, 32, 255) : new Color32(255, 230, 177, 255);
            }
            musicValue.text = Percent(VoyageSettings.Music);
            sfxValue.text = Percent(VoyageSettings.Effects);
            ambienceValue.text = Percent(VoyageSettings.Ambience);
            if (backdrop != null) backdrop.SetFloat(Motion, VoyageSettings.ReducedMotion ? 0 : 1);
        }

        private static string Percent(float value) => $"{Mathf.RoundToInt(value * 100)}%";

        private void Update()
        {
            // Escape on desktop, the system back button on Android: close the open panel.
            var keys = UnityEngine.InputSystem.Keyboard.current;
            if (loading || keys == null || !keys.escapeKey.wasPressedThisFrame) return;
            if (settings.activeSelf) CloseSettings();
            else if (chart.activeSelf) ClosePanel(chart);
            else if (quests.activeSelf) ClosePanel(quests);
        }

        private void LateUpdate()
        {
            ApplyLayout();
            title.localScale = VoyageSettings.ReducedMotion ? Vector3.one :
                Vector3.one * (1 + .007f * Mathf.Sin(Time.unscaledTime * 1.1f));
        }

        private void ApplyLayout()
        {
            var size = new Vector2Int(DeviceScreen.width, DeviceScreen.height);
            var safe = DeviceScreen.safeArea;
            if (size.x <= 0 || size.y <= 0 || (size == lastSize && safe == lastSafe)) return;
            lastSize = size;
            lastSafe = safe;
            PlaceForViewport(size, safe);
        }

        private void PlaceForViewport(Vector2Int size, Rect safe)
        {
            Place(safeRoot, safe.xMin / size.x, safe.yMin / size.y, safe.xMax / size.x, safe.yMax / size.y);
            float screenAspect = (float)size.x / size.y;
            float paintAspect = (float)painting.texture.width / painting.texture.height;
            float u = Mathf.Min(1, screenAspect / paintAspect);
            float v = Mathf.Min(1, paintAspect / screenAspect);
            painting.uvRect = new Rect((1 - u) * .5f, (1 - v) * .48f, u, v);
            if (safe.width > safe.height)
            {
                Place(title, .05f, .35f, .45f, .87f);
                Place(actions, 0, 0, 1, 1);
                Place((RectTransform)openSettings.transform, .025f, .815f, .115f, .963f);
                Place(renownBanner, .77f, .863f, .975f, .963f);
                Place((RectTransform)map.transform, .55f, .61f, .65f, .784f);
                Place((RectTransform)openQuests.transform, .658f, .61f, .758f, .784f);
                Place((RectTransform)roster.transform, .766f, .61f, .866f, .784f);
                Place((RectTransform)fieldGuide.transform, .874f, .61f, .974f, .784f);
                Place((RectTransform)openChart.transform, .55f, .305f, .974f, .486f);
                Place((RectTransform)endless.transform, .55f, .112f, .974f, .277f);
                Place(settingsPanel, .275f, .11f, .725f, .90f);
                Place(chartPanel, .11f, .07f, .89f, .93f);
                Place(questPanel, .21f, .09f, .79f, .91f);
            }
            else
            {
                float width = Mathf.Lerp(.88f, .67f, Mathf.InverseLerp(.47f, .76f, safe.width / safe.height));
                Place(title, .065f, .675f, .935f, .901f);
                Place(actions, 0, 0, 1, 1);
                Place((RectTransform)openSettings.transform, .035f, .899f, .191f, .979f);
                Place(renownBanner, .667f, .921f, .965f, .973f);
                float tileHeight = .182f * safe.width / safe.height;
                Place((RectTransform)map.transform, .035f, .63f - tileHeight, .217f, .63f);
                Place((RectTransform)openQuests.transform, .035f, .615f - tileHeight * 2, .217f, .615f - tileHeight);
                Place((RectTransform)roster.transform, .783f, .63f - tileHeight, .965f, .63f);
                Place((RectTransform)fieldGuide.transform, .783f, .615f - tileHeight * 2, .965f, .615f - tileHeight);
                float left = (1 - width) * .5f;
                Place((RectTransform)openChart.transform, left, .132f, 1 - left, .237f);
                Place((RectTransform)endless.transform, left, .037f, 1 - left, .119f);
                Place(settingsPanel, (1 - width) * .5f, .245f, (1 + width) * .5f, .76f);
                Place(chartPanel, .034f, .115f, .966f, .89f);
                Place(questPanel, (1 - width) * .5f, .14f, (1 + width) * .5f, .86f);
            }
        }

        internal static void Place(RectTransform rect, float left, float bottom, float right, float top)
        {
            rect.anchorMin = new Vector2(left, bottom);
            rect.anchorMax = new Vector2(right, top);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }
    }
}
