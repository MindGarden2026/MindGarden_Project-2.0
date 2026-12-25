using UnityEngine;
using UnityEngine.UI;

namespace MindGarden
{
    // [정원 가꾸기] 버튼과 밭 놓기 안내 패널
    public class GardenEditUI : GardenUIBase
    {
        [SerializeField] private GardenPlotEditor editor;

        private GameObject openButton, editPanel;
        private Text title, hint, doneText;
        private Button removeButton;

        private void OnEnable()
        {
            if (editor != null) editor.StateChanged += Refresh;
        }

        private void OnDisable()
        {
            if (editor != null) editor.StateChanged -= Refresh;
        }

        private void Start()
        {
            Refresh();
        }

        private void Refresh()
        {
            if (editor == null || openButton == null) return;
            openButton.SetActive(!editor.IsActive);
            editPanel.SetActive(editor.IsActive);
            if (!editor.IsActive) return;

            bool moving = editor.Transplanting != null;
            removeButton.gameObject.SetActive(!moving);
            doneText.text = moving ? "취소" : "완료";
            if (moving)
            {
                title.text = "나무 옮겨 심기";
                hint.text = "나무를 심을 밝은 칸을 눌러 주세요.\n밭은 비워져서 다시 쓸 수 있어요.";
                return;
            }

            GardenPlots p = editor.Plots;
            title.text = "밭 " + p.Count + " / " + p.MaxPlots;

            bool selected = editor.Selected != null;
            bool planted = selected && p.HasPlant(editor.Selected);
            removeButton.interactable = selected && !planted;

            int stage = 0;
            PlantData plant = null;
            if (planted && GardenPlants.Instance != null) plant = GardenPlants.Instance.PlantAt(editor.Selected, out stage);
            if (editor.SelectedTree != null) hint.text = "나무를 옮길 칸을 눌러 주세요.";
            else if (plant != null && !plant.IsHarvestable) hint.text = "나무가 자라는 밭이에요.\n다 자라면 정원으로 옮겨 심을 수 있어요.";
            else if (planted) hint.text = "식물이 자라는 밭이에요. 수확한 뒤에 옮길 수 있어요.";
            else if (selected) hint.text = "옮길 칸을 누르거나 거둬 주세요.";
            else if (p.Count >= p.MaxPlots) hint.text = "밭을 모두 놓았어요. 밭을 누르면 옮길 수 있어요.";
            else if (p.Count == 0) hint.text = "밝은 칸을 누르면 밭이 놓여요.";
            else hint.text = "밝은 칸에 더 놓거나, 밭을 눌러 옮겨 보세요.";
        }

        protected override void Build(RectTransform canvas)
        {
            // 평소: 오른쪽 아래 버튼
            Button open = MakeButton("Open", Safe, "정원 가꾸기", pillSprite, null, new Vector2(340f, 132f));
            Anchor(open.GetComponent<RectTransform>(), new Vector2(1f, 0f), new Vector2(-40f, 60f));
            open.onClick.AddListener(() => editor.Enter());
            openButton = open.gameObject;

            // 가꾸는 중: 아래 패널
            RectTransform panel = MakePanel("EditPanel", 500f);
            editPanel = panel.gameObject;
            title = MakeText("Title", panel, 48, TextAnchor.MiddleCenter);
            TopRow(title.rectTransform, PanelTop, 72f, 120f);
            hint = MakeText("Hint", panel, 36, TextAnchor.MiddleCenter);
            TopRow(hint.rectTransform, PanelTop + 76f, 114f, 80f);
            FitText(hint, 26);

            removeButton = MakeButton("Remove", panel, "거두기", buttonSprite, disabledSprite, new Vector2(400f, 132f));
            Anchor(removeButton.GetComponent<RectTransform>(), new Vector2(0f, 0f), new Vector2(80f, 60f));
            removeButton.onClick.AddListener(() => editor.RemoveSelected());

            Button done = MakeButton("Done", panel, "완료", buttonSprite, disabledSprite, new Vector2(400f, 132f));
            Anchor(done.GetComponent<RectTransform>(), new Vector2(1f, 0f), new Vector2(-80f, 60f));
            done.onClick.AddListener(() => editor.Exit());
            doneText = done.GetComponentInChildren<Text>();
        }
    }
}
