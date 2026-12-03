using Rivals.Battlefield;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Rivals.Harbor
{
    public sealed class VoyagePause : MonoBehaviour
    {
        [SerializeField] private PirateMatch match;
        [SerializeField] private new VoyageAudio audio;
        [SerializeField] private GameObject panel;
        [SerializeField] private Button open, resume, returnHome, finishedHome;
        [SerializeField] private RectTransform continueButton;

        private float beforePause = 1;
        private bool paused, loading;

        private void Start()
        {
            open.onClick.AddListener(Pause);
            resume.onClick.AddListener(Resume);
            returnHome.onClick.AddListener(Return);
            finishedHome.onClick.AddListener(Return);
        }

        private void Update()
        {
            var run = match.Run;
            if (run == null) return;
            var keys = Keyboard.current;
            if (keys != null && !loading && (keys.escapeKey.wasPressedThisFrame || keys.pKey.wasPressedThisFrame))
            {
                if (paused) Resume();
                else if (match.SelectedCard < 0 && match.EscapeConsumedFrame != Time.frameCount) Pause();
            }
            open.interactable = !paused && run.Phase == DefensePhase.Playing && !run.ResupplyPending && !match.InTutorial;
            bool showHarbor = run.Phase == DefensePhase.Ready || run.Phase == DefensePhase.Lost || run.Phase == DefensePhase.Won &&
                run.Mission.Index + 1 < VoyageCampaign.Count;
            if (finishedHome.gameObject.activeSelf == showHarbor) return;
            finishedHome.gameObject.SetActive(showHarbor);
            if (run.ResupplyPending) return;
            if (showHarbor) HarborMenu.Place(continueButton, .08f, .07f, .475f, .27f);
            else HarborMenu.Place(continueButton, .19f, .07f, .81f, .27f);
        }

        private void Pause() => Pause(true);

        private void Pause(bool playClick)
        {
            if (loading || paused || match.InTutorial || match.Run?.Phase != DefensePhase.Playing || match.Run.ResupplyPending) return;
            if (playClick) audio.Click();
            beforePause = Time.timeScale;
            Time.timeScale = 0;
            audio.Duck(true);
            paused = true;
            match.CancelPointerInteractions();
            panel.SetActive(true);
        }

        private void Resume()
        {
            if (!paused) return;
            audio.Click();
            Time.timeScale = beforePause;
            audio.Duck(false);
            paused = false;
            panel.SetActive(false);
        }

        private void Return()
        {
            if (loading) return;
            loading = true;
            Time.timeScale = 1;
            paused = false;
            VoyageSettings.Save();
            match.RecordProgress();
            SceneManager.LoadSceneAsync(HarborMenu.HarborScene);
        }

        // Phone calls, the home gesture or notification shade suspend the app; resume into the pause menu, not live combat.
        private void OnApplicationPause(bool suspended)
        {
            if (!suspended) return;
            VoyageSettings.Save();
            PauseForInterruption();
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused && Application.isMobilePlatform) PauseForInterruption();
        }

        private void PauseForInterruption()
        {
            if (loading || match.Run == null) return;
            if (paused || match.InTutorial || match.Run.Phase != DefensePhase.Playing || match.Run.ResupplyPending)
                match.CancelPointerInteractions();
            else
                Pause(false);
        }

        private void OnDestroy()
        {
            if (paused) Time.timeScale = beforePause;
        }
    }
}
