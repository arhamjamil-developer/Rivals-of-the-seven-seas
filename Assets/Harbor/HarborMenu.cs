using System.Collections;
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
        [SerializeField] private VoyageAudio audio;

        private static readonly int Motion = Shader.PropertyToID("_Motion");
        private Material backdrop;
        private Vector2Int lastSize;
        private Rect lastSafe;
        private bool loading;

        private void Start()
        {
            Time.timeScale = 1;
            fade.alpha = 1;
            backdrop = new Material(painting.material);
            painting.material = backdrop;
            endless.onClick.AddListener(() => BeginVoyage(null));
            roster.onClick.AddListener(() => Travel(RosterScene));
            openSettings.onClick.AddListener(OpenSettings);
            closeSettings.onClick.AddListener(CloseSettings);
            openChart.GetComponentInChildren<Text>().text = VoyageProgress.Cleared >= VoyageCampaign.Count ? "Seven Seas" :
                VoyageProgress.ReefTrainingComplete ? "Continue Voyage" : "Start Voyage";
            openChart.onClick.AddListener(() =>
            {
                if (VoyageProgress.Cleared >= VoyageCampaign.Count) OpenPanel(chart);
                else BeginVoyage(VoyageCampaign.Get(VoyageProgress.Unlocked));
            });
            AddChartButton();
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

        private void AddChartButton()
        {
            var map = Instantiate(openQuests, openQuests.transform.parent);
            map.name = "Open Sea Chart";
            map.GetComponentInChildren<Text>().text = "Chart";
            map.onClick.AddListener(() => OpenPanel(chart));
            Button[] shortcuts = { map, openQuests, roster, openSettings };
            for (int i = 0; i < shortcuts.Length; i++)
            {
                var rect = (RectTransform)shortcuts[i].transform;
                Place(rect, i * .25f, rect.anchorMin.y, (i + 1) * .25f - .018f, rect.anchorMax.y);
            }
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
            yield return Fade(1);
            SceneManager.LoadSceneAsync(scene, LoadSceneMode.Single);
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
            Place(safeRoot, safe.xMin / size.x, safe.yMin / size.y, safe.xMax / size.x, safe.yMax / size.y);
            float screenAspect = (float)size.x / size.y;
            float paintAspect = (float)painting.texture.width / painting.texture.height;
            float u = Mathf.Min(1, screenAspect / paintAspect);
            float v = Mathf.Min(1, paintAspect / screenAspect);
            painting.uvRect = new Rect((1 - u) * .5f, (1 - v) * .48f, u, v);
            if (safe.width > safe.height)
            {
                Place(title, .065f, .36f, .46f, .86f);
                Place(actions, .56f, .09f, .945f, .67f);
                Place(settingsPanel, .275f, .11f, .725f, .90f);
                Place(chartPanel, .11f, .07f, .89f, .93f);
                Place(questPanel, .21f, .09f, .79f, .91f);
            }
            else
            {
                float width = Mathf.Lerp(.88f, .67f, Mathf.InverseLerp(.47f, .76f, safe.width / safe.height));
                Place(title, .06f, .674f, .94f, .973f);
                Place(actions, (1 - width) * .5f, .023f, (1 + width) * .5f, .329f);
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
