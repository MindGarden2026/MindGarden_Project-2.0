using UnityEngine;
using UnityEngine.UI;

namespace MindGarden
{
    // 정원 손님을 눌렀을 때: 인사하거나 같이 사진을 찍어요
    public class GuestUI : GardenUIBase
    {
        [SerializeField] private GardenGuests guests;
        [SerializeField] private PhotoUI photo;

        private Window window;
        private Image picture;
        private Text about, likes;
        private Pet pet;

        protected override int SortingOrder { get { return 13; } }

        /// <summary>손님을 눌렀으면 true. nearest보다 멀면 앞의 것이 먼저예요</summary>
        public bool OnTap(Ray ray, float nearest)
        {
            float d;
            if (!guests.Hit(ray, out d) || d > nearest) return false;
            Open();
            return true;
        }

        private void Open()
        {
            pet = guests.Here;
            if (pet == null) return;
            guests.KeepHere();
            pet.Face(true);
            window.title.text = pet.Definition.displayName;
            picture.sprite = pet.Definition.IconOf(0);
            about.text = pet.Definition.profileText;
            likes.text = guests.Info.likes;
            ShowWindow(window);
        }

        private void Close()
        {
            window.root.SetActive(false);
            if (pet != null) pet.Face(false);
            pet = null;
        }

        private void Hello()
        {
            string did = guests.Greet();
            if (did.Length > 0) about.text = did;
        }

        private void Shoot()
        {
            Pet p = pet;
            Close();
            guests.KeepHere();
            if (p != null) photo.OpenWith(p);
        }

        protected override void Build(RectTransform canvas)
        {
            window = MakeWindow(canvas, "손님", 640f, Close);
            picture = NewRect("Picture", window.panel).gameObject.AddComponent<Image>();
            picture.preserveAspect = true;
            picture.raycastTarget = false;
            picture.rectTransform.sizeDelta = new Vector2(270f, 270f);
            Anchor(picture.rectTransform, new Vector2(0f, 1f), new Vector2(76f, -128f));
            about = Words(196f, 74f, 38);
            likes = Words(278f, 64f, 34);
            likes.color = TextSoft;
            Button hello = MakeButton("Hello", window.panel, "인사하기", buttonSprite, null, new Vector2(412f, 132f));
            Anchor(hello.GetComponent<RectTransform>(), new Vector2(0f, 0f), new Vector2(84f, 68f));
            hello.onClick.AddListener(Hello);
            Button shoot = MakeButton("Photo", window.panel, "같이 사진 찍기", disabledSprite, null, new Vector2(412f, 132f));
            Anchor(shoot.GetComponent<RectTransform>(), new Vector2(1f, 0f), new Vector2(-84f, 68f));
            shoot.onClick.AddListener(Shoot);
        }

        private Text Words(float top, float height, int size)
        {
            Text t = MakeText("Text", window.panel, size, TextAnchor.MiddleLeft);
            TopRow(t.rectTransform, top, height, 0f);
            t.rectTransform.offsetMin = new Vector2(370f, t.rectTransform.offsetMin.y);
            t.rectTransform.offsetMax = new Vector2(-66f, t.rectTransform.offsetMax.y);
            FitText(t, 24);
            return t;
        }
    }
}
