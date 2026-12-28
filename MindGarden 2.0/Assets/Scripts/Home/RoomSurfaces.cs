using UnityEngine;

namespace MindGarden
{
    // 방의 벽지와 바닥. 고른 것이 있으면 원래 벽과 마루 위에 얇은 면을 덮어 보여 줘요.
    //  - 처음 벽과 처음 마루는 덮지 않고 원래 모습 그대로예요.
    //  - 옷방에도 하나 있어서, 방과 같은 벽지와 바닥이 보여요.
    public class RoomSurfaces : MonoBehaviour
    {
        [SerializeField] private ShopKeeper keeper;
        [Tooltip("벽지, 벽 아래 나무판, 바닥을 덮는 면")]
        [SerializeField] private Renderer paper, panel, floor;

        private static readonly int MapId = Shader.PropertyToID("_BaseMap");
        private static readonly int ColorId = Shader.PropertyToID("_BaseColor");

        private MaterialPropertyBlock block;
        private ShopItem trying;

        private void OnEnable()
        {
            keeper.Shop.Changed += Refresh;
            Refresh();
        }

        private void OnDisable()
        {
            keeper.Shop.Changed -= Refresh;
            trying = null;
        }

        /// <summary>사기 전에 미리 발라 보기. null이면 원래 고른 것으로 돌아가요.</summary>
        public void Try(ShopItem item)
        {
            trying = item;
            Refresh();
        }

        private void Refresh()
        {
            ShopItem wall = Now(ShopItemKind.Wallpaper), ground = Now(ShopItemKind.Floor);
            bool papered = wall != null && wall.surface != null;
            paper.enabled = panel.enabled = papered;
            floor.enabled = ground != null && ground.surface != null;
            if (papered)
            {
                Paint(paper, wall.surface, Color.white);
                Paint(panel, null, wall.trim);
            }
            if (floor.enabled) Paint(floor, ground.surface, Color.white);
        }

        private ShopItem Now(ShopItemKind kind)
        {
            return trying != null && trying.kind == kind ? trying : keeper.Shop.GetSurface(kind);
        }

        private void Paint(Renderer r, Texture2D map, Color color)
        {
            if (block == null) block = new MaterialPropertyBlock();
            block.Clear();
            if (map != null) block.SetTexture(MapId, map);
            block.SetColor(ColorId, color);
            r.SetPropertyBlock(block);
        }
    }
}
