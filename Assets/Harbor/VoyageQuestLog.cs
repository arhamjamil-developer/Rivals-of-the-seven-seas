using System;
using Rivals.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Rivals.Harbor
{
    public sealed class VoyageQuestLog : MonoBehaviour
    {
        [Serializable]
        private struct Entry
        {
            public Text title, task, count, action;
            public Image meter;
            public Button claim;
        }

        [SerializeField] private new VoyageAudio audio;
        [SerializeField] private Text renown;
        [SerializeField] private Entry[] entries;
        private bool initialized;

        private void OnEnable()
        {
            if (!initialized)
            {
                for (int i = 0; i < entries.Length; i++)
                {
                    int index = i;
                    var row = (RectTransform)entries[i].claim.transform.parent;
                    if (row.name.StartsWith("Quest ", StringComparison.Ordinal)) RivalsUiTheme.Plate(row);
                    entries[i].claim.onClick.AddListener(() =>
                    {
                        if (!VoyageProgress.Claim(index)) return;
                        audio.Click();
                        Render();
                    });
                }
                initialized = true;
            }
            Render();
        }

        private void Render()
        {
            renown.resizeTextForBestFit = true;
            renown.resizeTextMinSize = 8;
            renown.text = $"{VoyageProgress.Renown} Renown\n{VoyageProgress.PennantProgress}";
            for (int i = 0; i < entries.Length; i++)
            {
                var entry = entries[i];
                var quest = VoyageProgress.Quests[i];
                int count = Mathf.Min(quest.Goal, VoyageProgress.Progress(i));
                bool claimed = VoyageProgress.Claimed(i);
                entry.title.text = quest.Name;
                entry.task.text = quest.Task;
                entry.count.text = $"{count} / {quest.Goal}";
                entry.meter.rectTransform.anchorMax = new Vector2(count / (float)quest.Goal, 1);
                bool ready = !claimed && count >= quest.Goal;
                RivalsUiTheme.StyleButton(entry.claim, ready);
                entry.claim.interactable = ready;
                entry.action.text = claimed ? "Claimed" : count >= quest.Goal ? "Claim" : $"+{quest.Reward}";
                entry.action.color = ready ? RivalsUiTheme.Ink : RivalsUiTheme.Pale;
            }
        }
    }
}
