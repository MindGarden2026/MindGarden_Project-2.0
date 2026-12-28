using UnityEngine;

namespace MindGarden
{
    // [방 꾸미기]: 방 전체가 보이게 카메라를 물리고 가구를 놓아요 (놓기·옮기기는 DecorEditor).
    //  - [벽지]와 [바닥]에서는 누른 것을 방에 바로 발라 보여 줘요. 산 것은 바로 쓰이고, 안 산 것은 미리 보기만 해요.
    public class RoomEditor : DecorEditor
    {
        [SerializeField] private RoomSurfaces surfaces;

        /// <summary>지금 고르는 것: 방 가구, 벽지, 바닥</summary>
        public ShopItemKind Tab { get; private set; } = ShopItemKind.RoomFurniture;
        /// <summary>아직 사지 않고 미리 발라 본 벽지나 바닥</summary>
        public ShopItem Trying { get; private set; }

        protected override bool CanTouch { get { return Tab == ShopItemKind.RoomFurniture; } }

        protected override void OnBegin()
        {
            Tab = ShopItemKind.RoomFurniture;
            Trying = null;
            rig.BeginDecorate();
        }

        protected override void OnEnd()
        {
            Trying = null;
            surfaces.Try(null);
            rig.EndDecorate();
        }

        public void OpenTab(ShopItemKind tab)
        {
            if (Tab == tab) return;
            Tab = tab;
            Trying = null;
            surfaces.Try(null);
            Deselect();
            Say(null);
        }

        /// <summary>벽지나 바닥을 눌렀을 때: 가진 것은 바로 바르고, 아니면 미리 보여 줘요</summary>
        public void Choose(ShopItem item)
        {
            if (Furniture.Shop.HasSurface(item))
            {
                Trying = null;
                surfaces.Try(null);
                if (Furniture.Keeper.UseSurface(item)) MarkTouched();
                Say(null);
                return;
            }
            Trying = Trying == item ? null : item;
            surfaces.Try(Trying);
            Say(null);
        }

        /// <summary>미리 발라 본 것을 햇살로 사서 바로 써요</summary>
        public void BuyTrying()
        {
            ShopItem item = Trying;
            if (item == null || !Furniture.Keeper.TryBuySurface(item)) return;
            Trying = null;
            surfaces.Try(null);
            MarkTouched();
            Say(item.displayName + ": 이제 내 것이에요. 언제든 다시 바꿀 수 있어요.");
        }
    }
}
