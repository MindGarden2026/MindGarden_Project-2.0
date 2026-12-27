using System.Collections;
using UnityEngine;

namespace MindGarden
{
    // 기분을 고른 뒤 "음악을 들어 볼까요?" 하고 한 번 물어봐요
    //  - 일기를 적는 창이 먼저예요. 그 창이 닫히면 물어봐요.
    //  - 바깥을 눌러 닫으면 지금 음악 그대로예요. 쉬어 가는 중에는 묻지 않아요.
    //  - [기타]처럼 음악이 없는 기분이나, 이미 그 음악이 흐르는 중이면 묻지 않아요.
    public class MoodMusicAsk : MonoBehaviour
    {
        [SerializeField] private ConfirmUI confirm;
        [SerializeField] private NoteUI note;
        [SerializeField] private SeedPickerUI messages;
        [SerializeField] private GardenPlotEditor editor;
        [SerializeField] private HomeController home;
        [Tooltip("일기 창이 뜰 때까지 기다리는 시간(초)")]
        [SerializeField] private float waitForJournal = 1.8f;
        [Tooltip("일기 창이 닫힌 뒤 쉬는 시간(초)")]
        [SerializeField] private float afterJournal = 0.5f;

        private void OnEnable() { EmotionRecords.Recorded += OnRecorded; }
        private void OnDisable() { EmotionRecords.Recorded -= OnRecorded; }

        private void OnRecorded(EmotionEntry entry)
        {
            StopAllCoroutines();        // 새 기분을 고르면 앞의 질문은 접어요
            if (entry == null || RestMode.On || !AudioManager.HasMoodMusic(entry.Emotion) || AudioManager.Mood == entry.Emotion) return;
            StartCoroutine(AskLater(entry.Emotion));
        }

        private IEnumerator AskLater(EmotionType type)
        {
            yield return new WaitForSecondsRealtime(waitForJournal);
            while (note.IsOpen) yield return null;
            yield return new WaitForSecondsRealtime(afterJournal);
            // 그사이 다른 일을 시작했으면 묻지 않아요
            if (note.IsOpen || confirm.IsOpen || AudioManager.Breathing || editor.IsBusy || home.IsMoving || home.Decorating || MeadowController.Active || VisitController.Active) yield break;

            bool on = AudioManager.Mood.HasValue;
            confirm.Open("음악을 들어 볼까요?",
                on ? "지금 마음에 어울리는\n다른 음악으로 바꿔 드릴까요?" : "마음이 차분해지는 음악이 있어요.\n안 들어도 괜찮아요.",
                on ? "바꾸기" : "들어 보기", on ? "원래 음악으로" : "지금 그대로",
                () => { AudioManager.SetMood(type); messages.Toast("차분한 음악을 틀었어요."); },
                () => { if (on) AudioManager.SetMood(null); });
        }
    }
}
