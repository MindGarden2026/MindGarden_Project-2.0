using System;
using System.Collections.Generic;
using UnityEngine;

namespace MindGarden
{
    /// <summary>직접 지어 준 반려동물 이름 한 줄</summary>
    [Serializable]
    public class PetNameSave
    {
        public int index;
        public string defId;
        public string name;
    }

    // 서버에 저장하는 내 정원 한 벌. 본인만 읽을 수 있어요.
    //  - 1월 9일 전에는 꿈과 낚시 수첩을 빼고 저장해요 (NewPolicy)
    //  - 들어가는 것: 밭과 식물, 햇살, 씨앗과 수확물, 가구, 옷, 반려동물, 도감, 집·방·반려동물 이름
    //  - 들어가지 않는 것: 마음 기록과 일기, 몽이가 부르는 내 이름, 친구 메모, 날씨 지역, 화면 설정
    [Serializable]
    public class CloudGarden
    {
        /// <summary>저장 형식 번호. ProgressData에 새로 기억할 것이 생긴 채로 출시할 때마다 1씩 올려요.
        /// 예전 앱이 새 정원을 불러오면 모르는 것을 버리고 다시 저장해서, 번호가 더 크면 불러오지 않게 막아요.
        /// 1: 0.2.0까지, 2: 몽이의 꿈, 낚시 수첩, 식당</summary>
        public const int CurrentVersion = 2;

        /// <summary>새 처리방침이 적용되는 2027년 1월 9일부터 꿈과 낚시 수첩도 서버에 저장하고, 찻집의 차와 간식도 선물할 수 있어요.
        /// 그 전까지는 이전 처리방침대로 휴대폰에만 둬요.</summary>
        public static bool NewPolicy { get { return DateTime.Now >= new DateTime(2027, 1, 9); } }

        public ProgressData progress;
        public bool partial;        // 꿈과 낚시 수첩을 빼고 저장한 정원
        public string house, room;
        public List<PetNameSave> petNames = new List<PetNameSave>();

        /// <summary>지금 이 휴대폰의 정원</summary>
        public static CloudGarden Now()
        {
            CloudGarden g = new CloudGarden { progress = ProgressStore.Data };
            if (!NewPolicy)
            {
                g.progress = JsonUtility.FromJson<ProgressData>(JsonUtility.ToJson(g.progress));     // 지금 정원은 건드리지 않게 따로 만들어요
                CopyDreams(new ProgressData(), g.progress);
                g.partial = true;
            }
            g.house = HomeNames.House == HomeNames.DefaultHouse ? "" : HomeNames.House;
            g.room = HomeNames.Room == HomeNames.DefaultRoom ? "" : HomeNames.Room;
            List<PetEntry> pets = g.progress.shop.pets;
            for (int i = 0; i < pets.Count; i++)
            {
                string name = PetNames.Get(i, pets[i].defId);
                if (name.Length > 0) g.petNames.Add(new PetNameSave { index = i, defId = pets[i].defId, name = name });
            }
            return g;
        }

        /// <summary>이 휴대폰의 정원을 이것으로 바꿔요. 부른 뒤에는 게임을 다시 시작해야 해요.</summary>
        public void Apply()
        {
            HomeNames.SetHouse(house);
            HomeNames.SetRoom(room);
            foreach (PetNameSave p in petNames) PetNames.Set(p.index, p.defId, p.name);
            if (partial) CopyDreams(ProgressStore.Data, progress);      // 저장된 정원에 없는 것은 이 휴대폰의 것을 그대로 둬요
            ProgressStore.Replace(progress);
        }

        private static void CopyDreams(ProgressData from, ProgressData to)
        {
            to.dreamFound = from.dreamFound;
            to.dreams = from.dreams;
            to.smallDreams = from.smallDreams;
            to.smallSeeded = from.smallSeeded;
            to.green = from.green;
            to.catches = from.catches;
            to.meal = from.meal;
            to.dinerDay = from.dinerDay;
            to.dinerServed = from.dinerServed;
            to.partyDay = from.partyDay;
        }

        /// <summary>고를 때 보여 줄 한 줄</summary>
        public string Summary
        {
            get
            {
                string when = progress.lastSeenUnixSeconds > 0
                    ? DateTimeOffset.FromUnixTimeSeconds(progress.lastSeenUnixSeconds).ToLocalTime().ToString("M월 d일 HH:mm") : "처음";
                return when + ", 햇살 " + progress.sunshine + ", 밭 " + progress.plotCells.Count + "칸, 가구 " + progress.shop.placed.Count + "개";
            }
        }
    }
}
