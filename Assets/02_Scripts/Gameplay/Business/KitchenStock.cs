using System;
using System.Collections.Generic;
using HamPocha.Audio;
using HamPocha.Data;
using HamPocha.UI;
using UnityEngine;

namespace HamPocha.Gameplay
{
    [Serializable]
    public class KitchenCook
    {
        public int Menu = -1;
        // 0은 선택 기록 없음, 양수는 메뉴 번호에 1을 더한 값이다.
        public int LastRecipe;
        public int[] Ingredients = new int[Inventory.IngredientCount];

        // 신규 투입분은 순서를 저장한다. 이전 저장의 순서는 레시피 순서로 보완한다.
        public List<int> IngredientOrder = new List<int>();

        public float Remaining;

        public bool Started;
        public int StaffOrder;
        // 직원 조리의 출처다. 배정이 풀려도 저장 복원 때 수동 작업으로 바꾸지 않는다.
        public bool StaffPrepared;
        // 0은 미선점, -1은 주문 연결 전 플레이어 선택, 양수는 맡은 주문 번호다.
        public int PlayerOrder;

        public bool Ready { get { return Started && Remaining <= 0; } }
    }

    [Serializable]
    public class OutdoorCook
    {
        // 0은 선택 없음이며 양수는 야외 메뉴 ID + 1이다.
        public int Selection;
        // 진행 중인 1개와 별도로 재료를 차감한 대기 수량이다. 구버전 저장은 0으로 읽는다.
        public int Queued;

        public float Remaining;

        // 완성 뒤에는 아이콘용 메뉴를 남겨 두고, 다음 회차의 선택을 기다린다.
        public bool Started;
        public bool NeedsSelection;
        // 다음 직원 꼬치를 진열할 수 있을 때까지의 게임 시간(초).
        public float StaffWait;
        // 현재 조리 중인 한 개를 포함하며 예약할 때 재료를 차감한다.
        public int StaffReserved;
        // 아직 재료를 차감하지 않은 나머지 투입 횟수. 구 저장은 0이다.
        public int StaffLoadRemaining;
        public int LastStaffMenu;
        // 이미 익은 꼬치는 직접 인계 뒤에도 원래 메뉴와 진열 간격을 유지한다.
        public int StaffReady;
        public int StaffReadyMenu;
        public bool FinishingAtClose;
    }

    [Serializable]
    public class KitchenOrder
    {
        // 0 빈 자리, 1 이동, 2 접수 대기, 3 음식 대기, 4 퇴장
        public int Phase;
        public int Menu;
        public int Sequence;
        public bool PlayerCooking;
        public int WarnedPhase;
        public int ResidentTicket;
        public int Gold;
        public int Xp;

        public float Remaining;

        public bool ReplacementPending;

        public OrderOutcome ExitOutcome;
    }

    [Serializable]
    public class KitchenSaveData
    {
        public int Hand = -1;
        // 0은 빈 두 번째 손이다. 이전 저장에는 이 필드가 없다.
        public int SecondHand;
        // 직원의 실제 운반품. 0은 없음, 양수는 플레이어 품목 키+1이다.
        public int StaffHand;
        public int StaffHandOrder;
        public int StaffGrillSlot;
        public int LastStaffGrill;
        // 포차 직원이 다음 접시를 건넬 때까지의 게임 시간(초).
        public float StaffSaleWait;

        // 이전 저장에도 안전하도록 0을 선택 기록 없음으로 둔다.
        public int LastFridgeIngredient;
        public int LastFoodItem;

        // 저장 키를 유지한다. -1 빈 칸, 0~6 음식, 7~12 재료.
        public int[] Food = { -1, -1, -1, -1, -1 };

        public List<int> FoodStorageOrder = new List<int>();

        // 이전 실내 메뉴로 만든 야외 재고는 판매가 끝날 때까지 보존한다.
        public int[] Display = new int[7];
        public int[] SkewerDisplay = new int[OutdoorMenu.RecipeCount];

        // 꼬치 번호 다음에 이전 실내 음식 번호를 이어 붙여 마지막 진열 순서를 기록한다.
        public List<int> DisplayOrder = new List<int>();

        public OutdoorCook[] SkewerCooks = { new OutdoorCook(), new OutdoorCook(), new OutdoorCook() };
        public KitchenCook[] Inside = { new KitchenCook(), new KitchenCook(), new KitchenCook() };
        public KitchenCook[] Outside = { new KitchenCook(), new KitchenCook(), new KitchenCook() };
        public KitchenOrder[] Orders = { new KitchenOrder(), new KitchenOrder(), new KitchenOrder() };

        public int Sequence;
        public int NextIndoorResident;

        internal const float VisitIntervalSeconds = 1f;
        public float NextVisit = VisitIntervalSeconds;

        public bool InteriorView;
        public bool HasInteriorPosition;

        public Vector3 InteriorPosition;
    }

    // 물건은 냉장고, 손, 조리대, 음식보관대 중 한 곳에서만 소유한다.
    public sealed class KitchenStock
    {
        public KitchenSaveData State { get; private set; } = new KitchenSaveData();
        public int DisplayVersion { get; private set; }
        internal bool StaffStoringFood { get; private set; }
        internal int SecondHand => State.SecondHand - 1;

        private readonly Inventory _inventory;
        private readonly CookingStation _sales;

        public const int OutdoorDisplayLimit = 100;
        public const int OutdoorCookLimit = 5;
        internal const int StaffSkewerBatch = 3;

        private readonly float[] _outdoorCompletion = new float[3];
        private readonly int[] _outdoorWait = new int[3];
        private readonly int[] _staffSkewerWeights = new int[OutdoorMenu.RecipeCount];

        public KitchenStock(Inventory inventory, CookingStation sales)
        {
            _inventory = inventory;
            _sales = sales;
        }

        public RecipeData Recipe(int menu)
        {
            return _sales.Catalog.Recipes[menu];
        }

        public OutdoorRecipe Skewer(int menu)
        {
            return _sales.Catalog?.Outdoor?.GetRecipe(menu);
        }

        public bool IsSkewerUnlocked(int menu)
        {
            return Growth.IsSkewerUnlocked(_sales.Catalog, _sales.Progress, menu);
        }

        internal bool HasSkewerDisplayRoom(int menu)
        {
            return menu >= 0 && menu < State.SkewerDisplay.Length && State.SkewerDisplay[menu] < OutdoorDisplayLimit;
        }

        public int FirstLegacyDisplay()
        {
            for (int i = 0; i < State.Display.Length; i++)
                if (State.Display[i] > 0)
                    return i;

            return -1;
        }

        public bool HasDisplayStock()
        {
            if (FirstLegacyDisplay() >= 0)
                return true;

            foreach (int count in State.SkewerDisplay)
                if (count > 0)
                    return true;

            return false;
        }

        internal int DisplayStockCount()
        {
            int count = 0;

            foreach (int amount in State.Display)
                count += amount;

            foreach (int amount in State.SkewerDisplay)
                count += amount;

            return count;
        }

        internal bool HasUnstoredIngredients()
        {
            for (int index = 0; index < Inventory.IngredientTypeCount; index++)
                if (_inventory.GetCount((IngredientType)index) > 0)
                    return true;

            return false;
        }

        internal int LatestDisplayDish()
        {
            List<int> order = State.DisplayOrder;

            return order.Count > 0 ? order[order.Count - 1] : -1;
        }

        private bool HasDisplayedDish(int dish)
        {
            if (dish < 0)
                return false;

            if (dish < OutdoorMenu.RecipeCount)
                return State.SkewerDisplay[dish] > 0;

            int legacy = dish - OutdoorMenu.RecipeCount;

            return legacy < State.Display.Length && State.Display[legacy] > 0;
        }

        private void RestoreDisplayOrder()
        {
            List<int> saved = State.DisplayOrder;

            State.DisplayOrder = new List<int>();

            if (saved != null)
                foreach (int dish in saved)
                    if (HasDisplayedDish(dish) && !State.DisplayOrder.Contains(dish))
                        State.DisplayOrder.Add(dish);

            // 진열 순서가 없는 기존 저장은 메뉴 번호 순으로 표시한다.
            for (int dish = 0; dish < OutdoorMenu.RecipeCount + State.Display.Length; dish++)
                if (HasDisplayedDish(dish) && !State.DisplayOrder.Contains(dish))
                    State.DisplayOrder.Insert(0, dish);
        }

        private void MarkDisplayDish(int dish)
        {
            State.DisplayOrder.Remove(dish);
            State.DisplayOrder.Add(dish);
        }

        public bool TryRemoveDisplayFood(out int skewer, out RecipeId legacy)
        {
            skewer = -1;

            int legacyMenu = FirstLegacyDisplay();

            legacy = legacyMenu < 0 ? default : (RecipeId)legacyMenu;

            if (legacyMenu >= 0)
            {
                State.Display[legacyMenu]--;

                if (State.Display[legacyMenu] == 0)
                    State.DisplayOrder.Remove(OutdoorMenu.RecipeCount + legacyMenu);

                DisplayVersion++;

                return true;
            }

            for (int i = 0; i < State.SkewerDisplay.Length; i++)
            {
                if (State.SkewerDisplay[i] <= 0 || Skewer(i) == null)
                    continue;

                State.SkewerDisplay[i]--;

                if (State.SkewerDisplay[i] == 0)
                    State.DisplayOrder.Remove(i);

                DisplayVersion++;
                skewer = i;

                return true;
            }

            return false;
        }

        public bool IsUnlocked(int menu)
        {
            return menu >= 0 && menu < 7 && _sales.Progress.Foods[menu];
        }

        public KitchenSaveData Capture()
        {
            return JsonUtility.FromJson<KitchenSaveData>(JsonUtility.ToJson(State));
        }

        public void Restore(KitchenSaveData data)
        {
            State = data == null ? new KitchenSaveData() : JsonUtility.FromJson<KitchenSaveData>(JsonUtility.ToJson(data));
            State.NextVisit = Mathf.Min(State.NextVisit, KitchenSaveData.VisitIntervalSeconds);

            RestoreFoodStorageOrder();
            // 주문에 연결되지 않은 운반 음식은 남아 있는 보관칸으로 가져간다.
            StaffStoringFood = State.StaffHandOrder == 0 && Inventory.IsFoodKey(State.StaffHand - 1)
                && Array.IndexOf(State.Food, -1) >= 0;

            DisplayVersion++;

            // 구버전 화로·진열 배열은 실내 음식 번호로 그대로 소진한다.
            if (State.SkewerDisplay == null)
                State.SkewerDisplay = new int[OutdoorMenu.RecipeCount];

            RestoreDisplayOrder();

            if (State.SkewerCooks == null)
                State.SkewerCooks = new[] { new OutdoorCook(), new OutdoorCook(), new OutdoorCook() };

            Array.Clear(_outdoorCompletion, 0, _outdoorCompletion.Length);
            Array.Clear(_outdoorWait, 0, _outdoorWait.Length);

            RestoreIngredients(State.Inside);
            RestoreIngredients(State.Outside);
            // 구 저장은 플레이어 선점 필드가 없다. 실제 투입/조리 중인 수동 작업만 보완한다.
            foreach (KitchenCook cook in State.Inside)
            {
                if (cook.StaffOrder > 0)
                    cook.StaffPrepared = true;
                if (cook.StaffPrepared || cook.PlayerOrder != 0 || cook.Menu < 0)
                    continue;
                bool working = cook.Started;
                foreach (int count in cook.Ingredients)
                    working |= count > 0;
                if (working)
                    cook.PlayerOrder = -1;
            }

            foreach (KitchenCook cook in State.Inside)
                RestoreIngredientOrder(cook);
        }

        private void RestoreIngredientOrder(KitchenCook cook)
        {
            int[] remaining = (int[])cook.Ingredients.Clone();
            List<int> order = new List<int>();

            if (cook.IngredientOrder != null)
            {
                foreach (int ingredient in cook.IngredientOrder)
                {
                    if (ingredient < 0 || ingredient >= remaining.Length || remaining[ingredient] <= 0)
                        continue;

                    order.Add(ingredient);
                    remaining[ingredient]--;
                }
            }

            // 이전 저장에는 투입 순서가 없다. 레시피 순서로 채워 마지막 재료부터 회수한다.
            if (cook.Menu >= 0 && cook.Menu < 7)
            {
                foreach (RecipeIngredient item in Recipe(cook.Menu).Ingredients)
                {
                    int ingredient = (int)item.Ingredient;

                    while (remaining[ingredient] > 0)
                    {
                        order.Add(ingredient);
                        remaining[ingredient]--;
                    }
                }
            }

            for (int ingredient = 0; ingredient < remaining.Length; ingredient++)
                for (int count = 0; count < remaining[ingredient]; count++)
                    order.Add(ingredient);

            cook.IngredientOrder = order;
        }

        internal bool CanRecoverIngredient(int slot)
        {
            if (slot < 0 || slot >= State.Inside.Length || State.Hand != -1)
                return false;

            KitchenCook cook = State.Inside[slot];

            if (cook.Ready)
                return false;

            foreach (int count in cook.Ingredients)
                if (count > 0)
                    return true;

            return false;
        }

        internal bool TryRecoverIngredient(int slot)
        {
            if (!CanRecoverIngredient(slot))
                return false;

            KitchenCook cook = State.Inside[slot];

            RestoreIngredientOrder(cook);

            int last = cook.IngredientOrder.Count - 1;
            int ingredient = cook.IngredientOrder[last];

            bool canceled = cook.Started;
            cook.Started = false;
            cook.Remaining = 0f;
            cook.Ingredients[ingredient]--;
            cook.IngredientOrder.RemoveAt(last);
            State.Hand = Inventory.IngredientKey((IngredientType)ingredient);

            Debug.Log($"[Gameplay] event=kitchen_ingredient_recover result=completed slot={slot + 1} ingredient={(IngredientType)ingredient} canceled={canceled}");

            return true;
        }

        internal bool TryCancelQueuedSkewer(int slot, out string reason)
        {
            reason = "취소할 조리 대기가 없어요";

            if (slot < 0 || slot >= State.SkewerCooks.Length || State.Hand != -1)
                return false;

            OutdoorCook cook = State.SkewerCooks[slot];

            if (!cook.Started || cook.Queued <= 0)
                return false;

            OutdoorRecipe recipe = Skewer(cook.Selection - 1);

            if (recipe == null)
                return false;

            // 반환 전체를 먼저 확인해 공간 부족 시 재고와 대기열을 모두 유지한다.
            foreach (RecipeIngredient item in recipe.Ingredients)
            {
                if (_inventory.GetStorageCount(item.Ingredient) <= Inventory.FridgeLimit - item.Count)
                    continue;

                reason = "냉장고에 재료를 반환할 공간이 부족해요";
                Debug.LogWarning($"[Gameplay] event=outdoor_queue_cancel result=rejected reason=fridge_full slot={slot + 1}");

                return false;
            }

            if (!_inventory.TryRefundFridgeRecipe(recipe.Ingredients, 1))
                return false;

            cook.Queued--;

            reason = "조리 대기 1개를 취소하고 재료를 냉장고에 반환했어요";
            Debug.Log($"[Gameplay] event=outdoor_queue_cancel result=refunded slot={slot + 1} queued={cook.Queued}");

            return true;
        }

        private void RestoreIngredients(KitchenCook[] cooks)
        {
            foreach (KitchenCook cook in cooks)
            {
                if (cook.Ingredients.Length == Inventory.IngredientCount)
                    continue;

                Array.Resize(ref cook.Ingredients, Inventory.IngredientCount);

                if (cook.Started || cook.Menu < 0)
                    continue;

                for (int i = 0; i < cook.Ingredients.Length; i++)
                {
                    int extra = cook.Ingredients[i] - Need(cook.Menu, i);

                    if (extra <= 0 || !_inventory.TryReturnKitchenIngredient((IngredientType)i, extra))
                        continue;

                    cook.Ingredients[i] -= extra;

                    Debug.Log($"[Save] event=kitchen_ingredient_restore result=returned menu={cook.Menu} ingredient={(IngredientType)i} amount={extra}");
                }
            }
        }

        public static bool IsValid(KitchenSaveData data, bool requireSkewers = false)
        {
            if (data == null)
                return true;

            if (data.Hand < -1
                || data.StaffHand < 0 || data.StaffHand > Inventory.IndoorItemKeyCount
                || data.StaffHandOrder < 0 || (data.StaffHand == 0 && data.StaffHandOrder != 0)
                || data.Hand >= Inventory.IndoorItemKeyCount
                || data.SecondHand < 0
                || (data.SecondHand > 0 && (!Inventory.IsIngredientKey(data.Hand)
                    || !Inventory.IsIngredientKey(data.SecondHand - 1) || data.SecondHand > Inventory.IndoorItemKeyCount))
                || data.StaffGrillSlot < 0 || data.StaffGrillSlot > 3
                || data.LastStaffGrill < 0 || data.LastStaffGrill > 3
                || !IsStaffWait(data.StaffSaleWait, PochaKitchen.StaffPlateInterval)
                || data.Food == null
                || data.Food.Length != 5
                || data.Display == null
                || data.Display.Length != 7
                || data.Orders == null
                || data.Orders.Length != 3
                || data.LastFridgeIngredient < 0
                || data.LastFridgeIngredient > Inventory.IngredientCount
                || data.LastFoodItem < 0
                || data.LastFoodItem > Inventory.IndoorItemKeyCount
                || data.Sequence < 0
                || data.NextIndoorResident < 0
                || data.NextIndoorResident >= (int)CustomerKind.Child
                || !IsSeconds(data.NextVisit))
                return false;

            foreach (int item in data.Food)
                if (item < -1 || item >= Inventory.IndoorItemKeyCount)
                    return false;

            foreach (int count in data.Display)
                if (count < 0 || count > 100)
                    return false;

            foreach (KitchenOrder order in data.Orders)
                if (order == null
                    || order.Phase < 0
                    || order.Phase > 4
                    || order.Menu < 0
                    || order.Menu >= 7
                    || !IsSeconds(order.Remaining)
                    || (order.ReplacementPending && order.Phase != 0)
                    || order.Sequence < 0
                    || order.Gold < 0
                    || order.Xp < 0
                    || (order.WarnedPhase != 0 && order.WarnedPhase != 2 && order.WarnedPhase != 3)
                    || order.ResidentTicket < 0
                    || order.ResidentTicket > (int)CustomerKind.Child)
                    return false;

            Vector3 pos = data.InteriorPosition;

            if (data.HasInteriorPosition
                && (!(Mathf.Abs(pos.x) < 1000) || !(Mathf.Abs(pos.y) < 1000) || !(Mathf.Abs(pos.z) < 1000)))
                return false;

            return IsCookArray(data.Inside) && IsCookArray(data.Outside) && IsSkewerSaveValid(data, requireSkewers);
        }

        private static bool IsSkewerSaveValid(KitchenSaveData data, bool required)
        {
            if (data.SkewerCooks == null && data.SkewerDisplay == null)
                return !required;

            if (data.SkewerDisplay == null
                || data.SkewerDisplay.Length != OutdoorMenu.RecipeCount
                || data.SkewerCooks == null
                || data.SkewerCooks.Length != 3)
                return false;

            foreach (int count in data.SkewerDisplay)
                if (count < 0 || count > OutdoorDisplayLimit)
                    return false;

            foreach (OutdoorCook cook in data.SkewerCooks)
            {
                if (cook == null
                    || cook.Selection < 0
                    || cook.Selection > OutdoorMenu.RecipeCount
                    || !IsSeconds(cook.Remaining)
                    || !IsStaffWait(cook.StaffWait, PochaKitchen.StaffSkewerInterval * StaffSkewerBatch)
                    || cook.StaffReserved < 0 || cook.StaffReserved > StaffSkewerBatch
                    || cook.StaffLoadRemaining < 0 || cook.StaffLoadRemaining >= StaffSkewerBatch
                    || cook.StaffReady < 0 || cook.StaffReady > StaffSkewerBatch
                    || cook.StaffReadyMenu < 0 || cook.StaffReadyMenu > OutdoorMenu.RecipeCount
                    || (cook.StaffReady == 0) != (cook.StaffReadyMenu == 0)
                    || cook.StaffLoadRemaining + cook.StaffReserved + cook.StaffReady > StaffSkewerBatch
                    || (cook.StaffReady > 0 && (cook.StaffReserved > 0 || cook.StaffLoadRemaining > 0) && cook.Selection != cook.StaffReadyMenu)
                    || (cook.StaffLoadRemaining > 0 && (cook.Selection == 0 || cook.NeedsSelection))
                    || cook.LastStaffMenu < 0 || cook.LastStaffMenu > OutdoorMenu.RecipeCount
                    || (cook.StaffReserved > 0 && (cook.Selection == 0 || cook.NeedsSelection))
                    || cook.StaffReserved + cook.Queued > OutdoorCookLimit
                    || (cook.FinishingAtClose && (!cook.Started || cook.Queued != 0
                        || cook.StaffReserved != 0 || cook.StaffLoadRemaining != 0))
                    || (cook.Started && (cook.Selection == 0 || cook.NeedsSelection))
                    || cook.Queued < 0
                    || cook.Queued >= OutdoorCookLimit
                    || (!cook.Started && (cook.Remaining != 0 || cook.Queued != 0)))
                    return false;
            }

            return true;
        }

        private static bool IsCookArray(KitchenCook[] cooks)
        {
            if (cooks == null || cooks.Length != 3)
                return false;

            foreach (KitchenCook cook in cooks)
            {
                if (cook == null
                    || cook.Menu < -1
                    || cook.Menu >= 7
                    || cook.LastRecipe < 0
                    || cook.LastRecipe > 7
                    || cook.StaffOrder < 0
                    || cook.PlayerOrder < -1
                    || (cook.PlayerOrder != 0 && (cook.Menu < 0 || cook.StaffOrder > 0 || cook.StaffPrepared))
                    || (cook.StaffOrder > 0 && cook.Menu < 0)
                    || !IsSeconds(cook.Remaining)
                    || cook.Ingredients == null
                    || (cook.Ingredients.Length != 5 && cook.Ingredients.Length != Inventory.IngredientCount)
                    || (cook.Menu < 0 && (cook.Started || cook.Remaining > 0)))
                    return false;

                foreach (int count in cook.Ingredients)
                    if (count < 0 || count > 100)
                        return false;

                if (cook.IngredientOrder != null)
                {
                    if (cook.IngredientOrder.Count > Inventory.IngredientCount * 100)
                        return false;

                    foreach (int ingredient in cook.IngredientOrder)
                        if (ingredient < 0 || ingredient >= Inventory.IngredientCount)
                            return false;
                }
            }

            return true;
        }

        private static bool IsSeconds(float seconds)
        {
            return seconds >= 0 && seconds <= 3600;
        }

        private static bool IsStaffWait(float seconds, float interval)
        {
            return seconds >= 0 && seconds <= interval;
        }

        public int DepositBag()
        {
            return DepositBagWithAmounts(null);
        }

        internal int DepositBagWithAmounts(int[] deposited)
        {
            int moved = _inventory.DepositAllWithAmounts(deposited);

            if (moved > 0 && State.LastFridgeIngredient == 0)
            {
                for (int i = 0; i < Inventory.IngredientCount; i++)
                {
                    if (_inventory.GetStorageCount((IngredientType)i) == 0)
                        continue;

                    State.LastFridgeIngredient = i + 1;

                    break;
                }
            }

            return moved;
        }

        internal bool ProtectsTutorialCarrot
        {
            get
            {
                TutorialSaveData tutorial = _sales.Progress.Tutorial;

                return tutorial != null && tutorial.Enabled && tutorial.Step < 21 && !tutorial.TakeawayServed;
            }
        }

        internal bool HasStarterSaleStock => HasStarterStock(IngredientType.Carrot, RecipeId.CarrotSoup)
            || HasStarterStock(IngredientType.Bread, RecipeId.Toast);

        private bool HasStarterStock(IngredientType ingredient, RecipeId menu)
        {
            return _inventory.GetCount(ingredient) > 0
                || _inventory.GetBagFoodCount(menu) > 0
                || IndoorIngredientCount((int)ingredient) > 0
                || FoodAvailable((int)menu) > 0;
        }

        internal static bool IsStarterFood(int key) => key == (int)RecipeId.CarrotSoup + 5 || key == (int)RecipeId.Toast + 5;

        private static bool IsStarterIngredient(IngredientType ingredient) => ingredient is IngredientType.Carrot or IngredientType.Bread;

        internal bool CanDiscardHand
        {
            get
            {
                int hand = State.Hand;
                bool starterIngredient = Inventory.IsIngredientKey(hand) && IsStarterIngredient(Inventory.KeyIngredient(hand));
                if (TutorialUi.Current?.ProtectsStarterStock == true && (starterIngredient || IsStarterFood(hand))
                    && TutorialUi.Current.AllowsFirstDayDiscard(hand) == false)
                    return false;

                return !ProtectsTutorialCarrot
                    || !(hand == Inventory.IngredientKey(IngredientType.Carrot) && IndoorIngredientCount(0) <= 1
                        || hand == (int)RecipeId.CarrotSoup + 5 && FoodAvailable((int)RecipeId.CarrotSoup) <= 1 && IndoorIngredientCount(0) == 0);
            }
        }

        internal bool TryDiscardHand()
        {
            if (State.Hand < 0)
                return false;

            if (!CanDiscardHand)
            {
                Debug.Log("[Gameplay] event=kitchen_discard result=rejected reason=tutorial_stock");

                return false;
            }

            UseFirstHand();

            return true;
        }

        internal int TutorialSoupCookSlot()
        {
            for (int i = 0; i < State.Inside.Length; i++)
                if (State.Inside[i].Menu == (int)RecipeId.CarrotSoup && State.Inside[i].Started)
                    return i;

            for (int i = 0; i < State.Inside.Length; i++)
                if (State.Inside[i].Menu == (int)RecipeId.CarrotSoup)
                    return i;

            return -1;
        }

        internal int TutorialStoredItem()
        {
            int soup = System.Array.IndexOf(State.Food, (int)RecipeId.CarrotSoup);

            if (soup >= 0)
                return soup;

            if (_sales.Progress.Tutorial?.StartsInPocha == true || _inventory.GetStorageCount(IngredientType.Carrot) == 0)
                return System.Array.IndexOf(State.Food, (int)IngredientType.Carrot + 7);

            return -1;
        }

        private bool CanTakeInHand(int key, bool allowSecond)
        {
            return State.Hand < 0 || (allowSecond && SecondHand < 0
                && Inventory.IsIngredientKey(State.Hand) && Inventory.IsIngredientKey(key));
        }

        private void FillHand(int key)
        {
            if (State.Hand < 0)
                State.Hand = key;
            else
                State.SecondHand = key + 1;
        }

        internal void UseFirstHand()
        {
            State.Hand = SecondHand;
            State.SecondHand = 0;
        }

        public bool TakeIngredient(int key, bool allowSecond = false)
        {
            if (!CanTakeInHand(key, allowSecond) || key >= Inventory.IndoorItemKeyCount
                || !Inventory.IsIngredientKey(key)
                || !_inventory.TryTakeFridge(Inventory.KeyIngredient(key)))
                return false;

            FillHand(key);
            State.LastFridgeIngredient = (int)Inventory.KeyIngredient(key) + 1;

            Sfx.Play(SfxCue.Pickup);

            return true;
        }

        public bool PutIngredient()
        {
            if (!Inventory.IsIngredientKey(State.Hand)
                || !_inventory.TryPutFridge(Inventory.KeyIngredient(State.Hand)))
                return false;

            State.LastFridgeIngredient = (int)Inventory.KeyIngredient(State.Hand) + 1;
            UseFirstHand();

            Sfx.Play(SfxCue.Store);

            return true;
        }

        public int StoredItem(int slot)
        {
            int saved = State.Food[slot];

            if (saved < 0)
                return -1;

            return saved < 7 ? saved + 5 : Inventory.IngredientKey((IngredientType)(saved - 7));
        }

        internal int LatestStoredItem()
        {
            List<int> order = State.FoodStorageOrder;

            return order.Count > 0 ? StoredItem(order[order.Count - 1]) : -1;
        }

        private void RestoreFoodStorageOrder()
        {
            int occupied = 0;

            for (int i = 0; i < State.Food.Length; i++)
                if (State.Food[i] >= 0)
                    occupied |= 1 << i;

            List<int> order = State.FoodStorageOrder;

            if (order != null)
            {
                int seen = 0;

                foreach (int slot in order)
                {
                    if (slot < 0 || slot >= State.Food.Length || (seen & (1 << slot)) != 0)
                    {
                        seen = -1;

                        break;
                    }

                    seen |= 1 << slot;
                }

                if (seen == occupied)
                    return;
            }

            // 보관 순서가 없던 저장은 기존 칸 순서로 초기화한다.
            State.FoodStorageOrder = new List<int>();

            for (int i = 0; i < State.Food.Length; i++)
                if (State.Food[i] >= 0)
                    State.FoodStorageOrder.Add(i);
        }

        public bool StoreCarriedItem()
        {
            if (State.Hand < 0 || !TryStoreItem(State.Hand))
                return false;

            UseFirstHand();
            Sfx.Play(SfxCue.Store);

            return true;
        }

        internal bool TryPackCarriedFood(out int item)
        {
            item = State.Hand;
            if (!Inventory.IsFoodKey(item) || !_inventory.TryPackFood(item))
                return false;

            UseFirstHand();
            return true;
        }

        internal bool CanPackHands()
        {
            if (Inventory.IsFoodKey(State.Hand))
                return _inventory.GetBagFoodCount((RecipeId)(State.Hand - 5)) < int.MaxValue;
            if (Inventory.IsIngredientKey(State.Hand))
                return _inventory.CanPackIngredients(State.Hand, SecondHand);
            return true;
        }

        internal bool TryPackCarriedIngredient()
        {
            if (!Inventory.IsIngredientKey(State.Hand) || !_inventory.CanPackIngredients(State.Hand, SecondHand))
                return false;

            while (State.Hand >= 0)
            {
                _inventory.TryAdd(Inventory.KeyIngredient(State.Hand), 1);
                UseFirstHand();
            }
            return true;
        }

        // 직원이 조리대에서 음식을 집은 뒤에만 보관대의 마지막 한 칸을 남긴다.
        private int EmptyFoodSlot
        {
            get
            {
                int slot = Array.IndexOf(State.Food, -1);
                if (slot >= 0 && StaffStoringFood && Array.IndexOf(State.Food, -1, slot + 1) < 0)
                    return -1;
                return slot;
            }
        }

        internal bool HasFoodStorageSpace => EmptyFoodSlot >= 0;

        internal bool TryStoreBagFood(int key)
        {
            int slot = EmptyFoodSlot;
            if (slot < 0 || !Inventory.IsFoodKey(key) || !_inventory.TryUnpackFood(key))
                return false;

            StoreItem(slot, key);
            Sfx.Play(SfxCue.Store);
            return true;
        }

        private bool TryStoreItem(int key, bool fromStaff = false)
        {
            int slot = fromStaff ? Array.IndexOf(State.Food, -1) : EmptyFoodSlot;
            if (slot < 0)
                return false;

            StoreItem(slot, key);
            return true;
        }

        private void StoreItem(int slot, int key)
        {
            State.Food[slot] = Inventory.IsIngredientKey(key) ? (int)Inventory.KeyIngredient(key) + 7 : key - 5;
            State.FoodStorageOrder.Add(slot);
            State.LastFoodItem = key + 1;
        }

        internal void SettleIndoorFood(out int stored, out int discarded)
        {
            stored = 0;
            discarded = 0;

            if (Inventory.IsFoodKey(State.Hand))
            {
                if (TryStoreItem(State.Hand))
                    stored++;
                else
                    discarded++;

                UseFirstHand();
            }

            for (int i = 0; i < State.Inside.Length; i++)
            {
                KitchenCook cook = State.Inside[i];

                if (CanChangeMenu(i))
                    continue;

                if (!cook.Ready)
                {
                    // 마감한 회차의 주문만 해제하고 투입 재료와 조리 시간은 유지한다.
                    if (cook.PlayerOrder > 0)
                        cook.PlayerOrder = -1;

                    Debug.Log($"[Gameplay] event=kitchen_close_cook result=preserved slot={i + 1} menu={cook.Menu} started={cook.Started}");
                    continue;
                }

                if (TryStoreItem(cook.Menu + 5))
                    stored++;
                else
                    discarded++;

                State.Inside[i] = new KitchenCook { Menu = cook.Menu, LastRecipe = cook.LastRecipe };
            }
        }

        public bool TakeStoredItem(int slot, bool allowSecond = false)
        {
            if (slot < 0 || slot >= State.Food.Length)
                return false;
            int key = StoredItem(slot);
            if (key < 0 || !CanTakeInHand(key, allowSecond))
                return false;

            FillHand(key);
            State.LastFoodItem = key + 1;
            State.Food[slot] = -1;
            State.FoodStorageOrder.Remove(slot);

            Sfx.Play(SfxCue.Pickup);

            return true;
        }

        public bool SelectMenu(int slot, int menu)
        {
            if (!IsUnlocked(menu) || slot < 0 || slot >= State.Inside.Length || !CanChangeMenu(slot))
                return false;

            KitchenCook cook = State.Inside[slot];

            cook.Menu = menu;
            cook.LastRecipe = menu + 1;

            return true;
        }

        internal int OutdoorCookCount(int slot)
        {
            OutdoorCook cook = State.SkewerCooks[slot];

            if (cook.StaffReserved > 0)
                return cook.StaffReserved + cook.Queued;
            return cook.Started ? 1 + cook.Queued : 0;
        }

        internal bool HasStaffGrillWork(int slot)
        {
            OutdoorCook cook = State.SkewerCooks[slot];
            return cook.StaffReserved > 0 || cook.StaffLoadRemaining > 0;
        }

        internal bool TryQueueSkewer(int slot, int menu, out string message, out bool missingIngredients)
        {
            return QueueSkewer(slot, menu, takeOver: false, out message, out missingIngredients);
        }

        internal bool TryTakeOverSkewer(int slot, int menu, out string message, out bool missingIngredients)
        {
            return QueueSkewer(slot, menu, takeOver: true, out message, out missingIngredients);
        }

        private bool QueueSkewer(int slot, int menu, bool takeOver, out string message, out bool missingIngredients)
        {
            missingIngredients = false;
            message = "먼저 조리할 꼬치를 지정하세요";

            if (slot < 0 || slot >= Growth.OutdoorCookers(_sales.Progress))
                return false;

            OutdoorCook cook = State.SkewerCooks[slot];
            bool staffWork = HasStaffGrillWork(slot);

            bool addsToStaffCook = staffWork && cook.Started && cook.Selection == menu + 1 && !takeOver;
            if (cook.FinishingAtClose)
            {
                message = "마감 전 조리를 마무리하고 있어요";
                return false;
            }

            if (takeOver && cook.Started)
            {
                message = "화로가 이미 조리 중이에요";
                return false;
            }

            if (staffWork && !takeOver && !addsToStaffCook)
            {
                message = "야시장 직원이 예약한 화로예요";
                return false;
            }

            if (State.Outside[slot].Started || (!staffWork && cook.Started && cook.Selection != menu + 1))
            {
                message = "화로가 이미 조리 중이에요";

                return false;
            }

            if (!takeOver && OutdoorCookCount(slot) >= OutdoorCookLimit)
            {
                message = $"화로마다 최대 {OutdoorCookLimit}개까지 조리할 수 있어요";

                return false;
            }

            if (!IsSkewerUnlocked(menu))
            {
                message = Growth.SkewerRequirement(_sales.Catalog, _sales.Progress, menu);

                if (message.Length == 0)
                    message = "성장 메뉴에서 꼬치를 해금하세요";

                return false;
            }

            if (!HasSkewerDisplayRoom(menu))
            {
                message = "진열대가 가득 찼어요";

                return false;
            }

            OutdoorRecipe recipe = Skewer(menu);

            if (ProtectsSkewerIngredients(recipe))
            {
                message = "첫 영업에서는 당근 수프와 토스트에 쓸 재료예요";
                Debug.Log("[Gameplay] event=skewer_queue result=rejected reason=tutorial_stock");
                return false;
            }

            if (staffWork && takeOver)
            {
                OutdoorRecipe previous = Skewer(cook.Selection - 1);
                if (previous == null || !_inventory.TryReplaceFridgeRecipe(previous.Ingredients, cook.StaffReserved, recipe.Ingredients, out missingIngredients))
                {
                    message = missingIngredients ? "재료가 부족합니다." : "냉장고에 직원 재료를 반환할 공간이 부족해요";
                    Debug.Log($"[Gameplay] event=staff_skewer result=takeover_rejected slot={slot + 1} missing_ingredients={missingIngredients}");
                    return false;
                }

                Debug.Log($"[Gameplay] event=staff_skewer result=yielded_to_player slot={slot + 1} refunded={cook.StaffReserved} ready={cook.StaffReady}");
                cook.StaffReserved = 0;
                cook.StaffLoadRemaining = 0;
                cook.Started = false;
            }
            else if (!_inventory.TryConsumeFridgeIngredients(recipe.Ingredients))
            {
                missingIngredients = true;
                message = "재료가 부족합니다.";

                return false;
            }

            if (cook.Started)
            {
                cook.Queued++;
                if (addsToStaffCook)
                    Debug.Log($"[Gameplay] event=staff_skewer result=player_added slot={slot + 1} count={OutdoorCookCount(slot)}");
                message = $"꼬치를 예약했어요. ({OutdoorCookCount(slot)}/{OutdoorCookLimit})";

                return true;
            }

            cook.Selection = menu + 1;
            cook.NeedsSelection = false;
            StartSkewer(slot, cook, recipe);
            message = "꼬치 조리를 시작했어요";

            return true;
        }

        private static bool ProtectsSkewerIngredients(OutdoorRecipe recipe)
        {
            if (TutorialUi.Current?.ProtectsStarterStock != true)
                return false;

            foreach (RecipeIngredient item in recipe.Ingredients)
                if (IsStarterIngredient(item.Ingredient))
                    return true;
            return false;
        }

        internal int ChooseStaffSkewer(int slot, float sample)
        {
            int ownMenu = State.SkewerCooks[slot].LastStaffMenu - 1;
            int lastGrill = State.LastStaffGrill - 1;
            int lastMenu = lastGrill < 0 ? -1 : State.SkewerCooks[lastGrill].LastStaffMenu - 1;
            int lastPrice = lastMenu < 0 ? 0 : StaffSkewerPrice(lastMenu);
            int otherMenu = lastGrill == slot ? -1 : lastMenu;
            // 가격과 별개로 다른 화로의 직전 메뉴를 가장 나중에 허용한다.
            int bestRank = 3;
            int totalWeight = 0;
            int[] weights = _staffSkewerWeights;
            Array.Clear(weights, 0, weights.Length);

            for (int menu = 0; menu < weights.Length; menu++)
            {
                if (!IsSkewerUnlocked(menu) || !HasSkewerDisplayRoom(menu))
                    continue;
                OutdoorRecipe recipe = Skewer(menu);
                if (ProtectsSkewerIngredients(recipe) || !_inventory.HasFridgePortions(recipe.Ingredients, 1))
                    continue;

                int rank = menu == otherMenu ? 2 : menu == ownMenu ? 1 : 0;
                if (rank < bestRank)
                {
                    bestRank = rank;
                    totalWeight = 0;
                    Array.Clear(weights, 0, weights.Length);
                }
                if (rank != bestRank)
                    continue;

                int weight = lastPrice > 0 && StaffSkewerPrice(menu) > lastPrice ? 2 : 1;
                weights[menu] = weight;
                totalWeight += weight;
            }

            if (totalWeight == 0)
                return -1;
            int ticket = Mathf.Clamp((int)(sample * totalWeight), 0, totalWeight - 1);
            for (int menu = 0; menu < weights.Length; menu++)
            {
                ticket -= weights[menu];
                if (ticket < 0)
                    return menu;
            }
            return -1;
        }

        private int StaffSkewerPrice(int menu)
        {
            OutdoorRecipe recipe = Skewer(menu);
            return recipe == null ? 0 : Growth.SkewerPrice(_sales.Catalog, recipe, Growth.SkewerLevel(_sales.Progress, menu));
        }

        internal bool TryReserveStaffSkewers(int slot)
        {
            OutdoorCook cook = State.SkewerCooks[slot];
            if (cook.Started || HasStaffGrillWork(slot) || cook.StaffReady > 0 || cook.StaffWait > 0f || State.Outside[slot].Started)
                return false;

            int menu = ChooseStaffSkewer(slot, UnityEngine.Random.value);
            if (menu < 0 || !_inventory.TryConsumeFridgePortions(Skewer(menu).Ingredients, 1))
                return false;

            cook.Selection = menu + 1;
            cook.LastStaffMenu = menu + 1;
            cook.StaffReserved = 1;
            AddStaffSkewerWait(cook);
            cook.StaffLoadRemaining = StaffSkewerBatch - 1;
            cook.NeedsSelection = false;
            State.LastStaffGrill = slot + 1;
            StartSkewer(slot, cook, Skewer(menu));
            Debug.Log($"[Gameplay] event=staff_skewer result=loaded slot={slot + 1} menu={menu} count=1 remaining={cook.StaffLoadRemaining}");
            return true;
        }

        internal bool TryLoadStaffSkewer(int slot)
        {
            OutdoorCook cook = State.SkewerCooks[slot];
            if (cook.StaffLoadRemaining <= 0)
                return false;
            if (OutdoorCookCount(slot) >= OutdoorCookLimit)
            {
                cook.StaffLoadRemaining = 0;
                Debug.Log($"[Gameplay] event=staff_skewer result=loading_stopped reason=grill_full slot={slot + 1}");
                return false;
            }
            OutdoorRecipe recipe = Skewer(cook.Selection - 1);
            if (recipe == null || !_inventory.TryConsumeFridgePortions(recipe.Ingredients, 1))
            {
                cook.StaffLoadRemaining = 0;
                Debug.Log($"[Gameplay] event=staff_skewer result=loading_stopped reason=ingredients slot={slot + 1}");
                return false;
            }
            if (cook.Started && cook.StaffReserved == 0)
                cook.Queued++;
            else
                cook.StaffReserved++;
            AddStaffSkewerWait(cook);
            cook.StaffLoadRemaining--;
            if (!cook.Started)
                StartSkewer(slot, cook, recipe);
            Debug.Log($"[Gameplay] event=staff_skewer result=loaded slot={slot + 1} count={cook.StaffReserved} remaining={cook.StaffLoadRemaining}");
            return true;
        }

        private void StartSkewer(int slot, OutdoorCook cook, OutdoorRecipe recipe)
        {
            cook.Started = true;
            cook.Remaining = recipe.CookingSeconds;
            _outdoorWait[slot] = 0;
            _outdoorCompletion[slot] = 0f;

            _sales.PlayBusinessSound(SfxCue.Cook);
        }

        private static void AddStaffSkewerWait(OutdoorCook cook)
        {
            cook.StaffWait = Mathf.Min(PochaKitchen.StaffSkewerInterval * StaffSkewerBatch,
                cook.StaffWait + PochaKitchen.StaffSkewerInterval);
        }

        internal void PrepareSkewersForClose()
        {
            for (int slot = 0; slot < State.SkewerCooks.Length; slot++)
                PrepareSkewerForClose(slot);
        }

        private bool PrepareSkewerForClose(int slot)
        {
            OutdoorCook cook = State.SkewerCooks[slot];
            if (cook.FinishingAtClose)
                return true;

            int refund = OutdoorCookCount(slot) - (cook.Started ? 1 : 0);
            if (refund > 0 && !TryRefundClosingSkewers(slot, cook.Selection - 1, refund))
                return false;

            cook.Queued = 0;
            cook.StaffReserved = 0;
            cook.StaffLoadRemaining = 0;
            if (cook.Started)
            {
                cook.FinishingAtClose = true;
                Debug.Log($"[Gameplay] event=outdoor_cooking result=finishing_at_close slot={slot + 1} refunded={refund}");
            }
            else
            {
                cook.Selection = 0;
                cook.NeedsSelection = true;
            }
            return true;
        }

        private bool TryRefundClosingSkewers(int slot, int menu, int portions)
        {
            OutdoorRecipe recipe = Skewer(menu);
            if (recipe != null && _inventory.TryRefundFridgeRecipe(recipe.Ingredients, portions))
                return true;
            LogOutdoorWait(slot, menu, 2, "close_refund_failed");
            return false;
        }

        internal bool RefundSkewerCook(int slot)
        {
            OutdoorCook cook = State.SkewerCooks[slot];
            int menu = cook.Selection - 1;
            int count = OutdoorCookCount(slot);
            OutdoorRecipe recipe = Skewer(menu);
            if (recipe == null || !_inventory.TryRefundFridgeRecipe(recipe.Ingredients, count))
            {
                Debug.LogError($"[Gameplay] event=outdoor_cooking result=refund_failed slot={slot + 1} menu={menu} count={count}");
                return false;
            }

            cook.Started = false;
            cook.Remaining = 0f;
            cook.Queued = 0;
            cook.StaffReserved = 0;
            cook.StaffLoadRemaining = 0;
            cook.FinishingAtClose = false;
            cook.NeedsSelection = true;
            _outdoorWait[slot] = 0;
            _outdoorCompletion[slot] = 0f;
            Debug.Log($"[Gameplay] event=outdoor_cooking result=canceled_and_refunded slot={slot + 1} menu={menu} count={count}");
            return true;
        }

        internal float CookingProgress(int slot, bool outdoors)
        {
            if (outdoors && !State.Outside[slot].Started)
            {
                OutdoorCook current = State.SkewerCooks[slot];

                if (_outdoorCompletion[slot] > 0f)
                    return 1f;

                OutdoorRecipe skewer = current.Started ? Skewer(current.Selection - 1) : null;

                return skewer == null ? 0f : 1f - Mathf.Clamp01(current.Remaining / skewer.CookingSeconds);
            }

            KitchenCook cook = outdoors ? State.Outside[slot] : State.Inside[slot];

            if (!cook.Started)
                return 0f;

            float duration = Recipe(cook.Menu).GetCookingSeconds(outdoors);

            return 1f - Mathf.Clamp01(cook.Remaining / Mathf.Max(.01f, duration));
        }

        public bool Insert(int slot)
        {
            if (!CanInsert(slot))
                return false;

            KitchenCook cook = State.Inside[slot];

            int ingredient = (int)Inventory.KeyIngredient(State.Hand);

            cook.Menu = SelectedIndoorMenu(cook);
            cook.Ingredients[ingredient]++;

            if (cook.IngredientOrder == null)
                cook.IngredientOrder = new List<int>();

            cook.IngredientOrder.Add(ingredient);
            UseFirstHand();

            foreach (RecipeIngredient item in Recipe(cook.Menu).Ingredients)
            {
                if (cook.Ingredients[(int)item.Ingredient] >= item.Count)
                    continue;

                Sfx.Play(SfxCue.Cook);

                return true;
            }

            StartCooking(cook);

            return true;
        }

        internal bool PrepareStaffCook(int slot, KitchenOrder order)
        {
            if (!CanChangeMenu(slot) || State.Inside[slot].PlayerOrder > 0 || order.PlayerCooking
                || order.Phase != 3 || order.Sequence <= 0 || !IsUnlocked(order.Menu))
                return false;

            KitchenCook cook = State.Inside[slot];
            cook.Menu = order.Menu;
            cook.LastRecipe = order.Menu + 1;
            cook.PlayerOrder = 0;
            cook.StaffOrder = order.Sequence;
            cook.StaffPrepared = true;
            Debug.Log($"[Gameplay] event=staff_cook result=recipe_selected slot={slot + 1} order={order.Sequence}");
            return true;
        }

        internal bool InsertStaffIngredient(int slot, IngredientType ingredient)
        {
            KitchenCook cook = State.Inside[slot];
            int index = (int)ingredient;
            if (cook.StaffOrder <= 0 || cook.Started || cook.Ingredients[index] >= Need(cook.Menu, index)
                || !_inventory.TryTakeFridge(ingredient))
                return false;

            cook.Ingredients[index]++;
            if (cook.IngredientOrder == null)
                cook.IngredientOrder = new List<int>();
            cook.IngredientOrder.Add(index);
            StartStaffCook(slot);
            Debug.Log($"[Gameplay] event=staff_cook result=ingredient_inserted slot={slot + 1} order={cook.StaffOrder} ingredient={ingredient}");
            return true;
        }

        internal void StartStaffCook(int slot)
        {
            KitchenCook cook = State.Inside[slot];
            if (cook.Started || cook.StaffOrder <= 0)
                return;

            foreach (RecipeIngredient item in Recipe(cook.Menu).Ingredients)
                if (cook.Ingredients[(int)item.Ingredient] < item.Count)
                    return;

            StartCooking(cook);
        }

        internal void ReleaseStaffCook(int slot)
        {
            KitchenCook cook = State.Inside[slot];
            cook.StaffOrder = 0;
        }

        internal void AbandonStaffCook(int slot)
        {
            KitchenCook cook = State.Inside[slot];
            if (!cook.Started)
            {
                for (int index = 0; index < cook.Ingredients.Length; index++)
                {
                    int count = cook.Ingredients[index];
                    if (count == 0 || !_inventory.TryReturnKitchenIngredient((IngredientType)index, count))
                        continue;

                    cook.Ingredients[index] = 0;
                    cook.IngredientOrder?.RemoveAll(ingredient => ingredient == index);
                }
            }
            ReleaseStaffCook(slot);
            Debug.Log($"[Gameplay] event=staff_cook result=abandoned slot={slot + 1}");
        }

        internal bool ServeStaffCook(int slot, KitchenOrder order)
        {
            KitchenCook cook = State.Inside[slot];
            if (!cook.Ready || cook.StaffOrder != order.Sequence || cook.Menu != order.Menu || order.Phase != 3 || order.Remaining <= 0)
                return false;

            State.Inside[slot] = new KitchenCook { Menu = cook.LastRecipe - 1, LastRecipe = cook.LastRecipe };
            return true;
        }

        internal int FindStaffStoredItem(int key)
        {
            for (int slot = 0; slot < State.Food.Length; slot++)
                if (StoredItem(slot) == key)
                    return slot;
            return -1;
        }

        internal bool TakeStaffStoredItem(int slot, int key, int order)
        {
            if (State.StaffHand != 0 || slot < 0 || slot >= State.Food.Length || StoredItem(slot) != key)
                return false;
            State.StaffHand = key + 1;
            State.StaffHandOrder = order;
            State.Food[slot] = -1;
            State.FoodStorageOrder.Remove(slot);
            Debug.Log($"[Gameplay] event=staff_pickup result=stored_item slot={slot + 1} key={key} order={order}");
            return true;
        }

        internal bool TakeStaffCook(int slot, KitchenOrder order)
        {
            KitchenCook cook = State.Inside[slot];
            if (State.StaffHand != 0 || !cook.Ready || cook.StaffOrder != order.Sequence || cook.Menu != order.Menu
                || order.Sequence <= 0 || order.Phase != 3 || order.Remaining <= 0f || order.PlayerCooking)
                return false;
            MoveCookToStaffHand(slot, order.Sequence);
            Debug.Log($"[Gameplay] event=staff_pickup result=cooked_food slot={slot + 1} order={order.Sequence}");
            return true;
        }

        internal bool TakeStaffCookForStorage(int slot)
        {
            KitchenCook cook = State.Inside[slot];
            if (State.StaffHand != 0 || !HasFoodStorageSpace || !cook.Ready || cook.StaffOrder != 0 || cook.PlayerOrder > 0)
                return false;
            MoveCookToStaffHand(slot, 0);
            StaffStoringFood = true;
            Debug.Log($"[Gameplay] event=staff_pickup result=for_storage slot={slot + 1} menu={cook.Menu}");
            return true;
        }

        private void MoveCookToStaffHand(int slot, int order)
        {
            int menu = State.Inside[slot].Menu;
            State.StaffHand = menu + 6;
            State.StaffHandOrder = order;
            State.Inside[slot] = new KitchenCook { LastRecipe = menu + 1, Menu = menu };
        }

        internal bool TakeStaffFridgeIngredient(IngredientType ingredient, int order)
        {
            if (State.StaffHand != 0 || !_inventory.TryTakeFridge(ingredient))
                return false;
            State.StaffHand = Inventory.IngredientKey(ingredient) + 1;
            State.StaffHandOrder = order;
            return true;
        }

        internal bool InsertStaffHand(int slot)
        {
            int key = State.StaffHand - 1;
            KitchenCook cook = State.Inside[slot];
            if (!Inventory.IsIngredientKey(key) || cook.Started || cook.Menu < 0
                || cook.StaffOrder != State.StaffHandOrder || cook.StaffOrder <= 0)
                return false;
            int ingredient = (int)Inventory.KeyIngredient(key);
            if (cook.Ingredients[ingredient] >= Need(cook.Menu, ingredient))
                return false;
            cook.Ingredients[ingredient]++;
            if (cook.IngredientOrder == null)
                cook.IngredientOrder = new List<int>();
            cook.IngredientOrder.Add(ingredient);
            ClearStaffHand();
            StartStaffCook(slot);
            Debug.Log($"[Gameplay] event=staff_cook result=held_ingredient_inserted slot={slot + 1} ingredient={ingredient}");
            return true;
        }

        internal bool ServeStaffHand(KitchenOrder order)
        {
            if (State.StaffHand != order.Menu + 6 || State.StaffHandOrder != order.Sequence
                || order.Phase != 3 || order.Remaining <= 0f || order.PlayerCooking)
                return false;
            ClearStaffHand();
            return true;
        }

        internal bool ReturnStaffHand()
        {
            if (State.StaffHand == 0)
                return true;
            int key = State.StaffHand - 1;
            bool returned = TryStoreItem(key, fromStaff: true);
            if (!returned && Inventory.IsIngredientKey(key))
                returned = _inventory.TryReturnKitchenIngredient(Inventory.KeyIngredient(key), 1);
            if (!returned && Inventory.IsFoodKey(key))
            {
                for (int slot = 0; slot < State.Inside.Length; slot++)
                {
                    if (!CanChangeMenu(slot) || State.Inside[slot].PlayerOrder > 0)
                        continue;
                    State.Inside[slot] = new KitchenCook { Menu = key - 5, LastRecipe = key - 4,
                        Started = true, StaffPrepared = true };
                    returned = true;
                    break;
                }
            }
            if (!returned)
                return false;
            ClearStaffHand();
            Debug.Log("[Gameplay] event=staff_hand result=returned");
            return true;
        }

        private void ClearStaffHand()
        {
            StaffStoringFood = false;
            State.StaffHand = 0;
            State.StaffHandOrder = 0;
        }

        internal bool HasStaffIngredients(int menu, KitchenCook cook = null)
        {
            foreach (RecipeIngredient need in Recipe(menu).Ingredients)
            {
                int available = _inventory.GetStorageCount(need.Ingredient);
                for (int slot = 0; slot < State.Food.Length; slot++)
                    if (StoredItem(slot) == Inventory.IngredientKey(need.Ingredient))
                        available++;
                if (cook != null)
                    available += cook.Ingredients[(int)need.Ingredient];
                if (State.StaffHand == Inventory.IngredientKey(need.Ingredient) + 1)
                    available++;
                if (available < need.Count)
                    return false;
            }
            return true;
        }

        public bool CanInsert(int slot)
        {
            KitchenCook cook = State.Inside[slot];

            if (cook.Started || !Inventory.IsIngredientKey(State.Hand))
                return false;

            int menu = SelectedIndoorMenu(cook);
            IngredientType held = Inventory.KeyIngredient(State.Hand);
            int ingredient = (int)held;

            if (TutorialUi.Current?.ProtectsStarterStock == true && IsStarterIngredient(held) && !IsStarterFood(menu + 5))
                return false;

            if (ProtectsTutorialCarrot
                && ingredient == (int)IngredientType.Carrot
                && menu != (int)RecipeId.CarrotSoup
                && IndoorIngredientCount(ingredient) <= 1)
                return false;

            return menu >= 0
                && cook.Ingredients[ingredient] < Need(menu, ingredient);
        }

        internal int SelectedIndoorMenu(KitchenCook cook)
        {
            if (cook.Menu >= 0)
                return cook.Menu;

            // 이전 저장은 완성 음식을 꺼내면 선택을 LastRecipe에만 남겼다.
            int lastMenu = cook.LastRecipe - 1;

            return IsUnlocked(lastMenu) ? lastMenu : -1;
        }

        public bool CanChangeMenu(int slot)
        {
            KitchenCook cook = State.Inside[slot];

            if (cook.Started)
                return false;

            foreach (int count in cook.Ingredients)
                if (count > 0)
                    return false;

            return true;
        }

        public bool TakeCooked(int slot)
        {
            KitchenCook cook = State.Inside[slot];

            if (State.Hand != -1 || !cook.Ready)
                return false;

            State.Hand = cook.Menu + 5;
            State.Inside[slot] = new KitchenCook { Menu = cook.Menu, LastRecipe = cook.Menu + 1 };

            Sfx.Play(SfxCue.Pickup);

            return true;
        }

        private bool HasAcceptedOrder(int menu)
        {
            foreach (KitchenOrder order in State.Orders)
                if (order.Phase == 3 && order.Remaining > 0f && order.Menu == menu)
                    return true;

            return false;
        }

        public void UpdateCooks(float seconds, bool outdoorOpen)
        {
            float worldSeconds = outdoorOpen ? _sales.Clock.ToWorldSeconds(seconds) : 0f;
            for (int i = 0; i < 3; i++)
            {
                _outdoorCompletion[i] = Mathf.Max(0f, _outdoorCompletion[i] - seconds);

                KitchenCook indoor = State.Inside[i];

                // 직접 조리는 마감 대기에도 계속된다. 직원 조리는 기존 주문 기준을 유지한다.
                if (!indoor.StaffPrepared || !_sales.IsClosing || HasAcceptedOrder(indoor.Menu))
                    Advance(indoor, seconds, SfxCue.IndoorCookReady);

                OutdoorCook outdoor = State.SkewerCooks[i];
                if (!outdoorOpen)
                {
                    if (PrepareSkewerForClose(i) && outdoor.FinishingAtClose)
                        UpdateSkewer(i, seconds, false);
                    continue;
                }

                outdoor.StaffWait = Mathf.Max(0f, outdoor.StaffWait - worldSeconds);
                KitchenCook legacy = State.Outside[i];

                if (legacy.Started)
                {
                    Advance(legacy, seconds, SfxCue.CookReady);

                    if (legacy.Ready && State.Display[legacy.Menu] < OutdoorDisplayLimit)
                    {
                        State.Display[legacy.Menu]++;

                        MarkDisplayDish(OutdoorMenu.RecipeCount + legacy.Menu);

                        DisplayVersion++;
                        State.Outside[i] = new KitchenCook { LastRecipe = legacy.Menu + 1 };
                        _outdoorCompletion[i] = 1f;

                        Debug.Log($"[Gameplay] event=outdoor_display result=legacy_stocked menu={legacy.Menu}");
                    }

                    continue;
                }

                if (i < Growth.OutdoorCookers(_sales.Progress))
                    UpdateSkewer(i, seconds, true);
            }
        }

        private void UpdateSkewer(int slot, float seconds, bool outdoorOpen)
        {
            OutdoorCook cook = State.SkewerCooks[slot];
            int menu = cook.Selection - 1;
            if (outdoorOpen)
                DisplayStaffSkewer(slot, cook);

            if ((!cook.Started && cook.StaffReserved == 0) || !IsSkewerUnlocked(menu))
                return;

            OutdoorRecipe recipe = Skewer(menu);
            if (cook.FinishingAtClose)
            {
                cook.Remaining = Mathf.Max(0f, cook.Remaining - seconds);
                if (cook.Remaining > 0f)
                    return;

                bool displayRoom = HasSkewerDisplayRoom(menu);
                if (displayRoom)
                    StockFinishedSkewer(menu);
                else if (!TryRefundClosingSkewers(slot, menu, 1))
                    return;

                cook.Started = false;
                cook.FinishingAtClose = false;
                cook.Selection = 0;
                cook.NeedsSelection = true;
                _outdoorCompletion[slot] = 0f;
                Debug.Log($"[Gameplay] event=outdoor_cooking result=finished_at_close slot={slot + 1} stocked={displayRoom}");
                return;
            }
            if (!cook.Started)
            {
                // 이전 저장에는 준비된 직원 재료가 아직 굽기 시작하지 않은 상태로 남을 수 있다.
                StartSkewer(slot, cook, recipe);
                Debug.Log($"[Gameplay] event=staff_skewer result=started_after_restore slot={slot + 1} menu={menu}");
            }

            if (cook.StaffReserved > 0)
            {
                cook.Remaining = Mathf.Max(0f, cook.Remaining - seconds);
                if (cook.Remaining > 0f)
                    return;

                cook.StaffReserved--;
                cook.StaffReady++;
                cook.StaffReadyMenu = cook.Selection;
                Debug.Log($"[Gameplay] event=staff_skewer result=cooked slot={slot + 1} menu={menu} reserved={cook.StaffReserved} ready={cook.StaffReady}");

                if (cook.StaffReserved > 0)
                    StartSkewer(slot, cook, recipe);
                else if (cook.Queued > 0)
                {
                    cook.Queued--;
                    StartSkewer(slot, cook, recipe);
                }
                else
                {
                    cook.Started = false;
                    cook.NeedsSelection = cook.StaffLoadRemaining == 0;
                }

                DisplayStaffSkewer(slot, cook);
                return;
            }

            if (!HasSkewerDisplayRoom(menu))
            {
                LogOutdoorWait(slot, menu, 1, "display_full");

                return;
            }

            if (_outdoorWait[slot] != 0)
            {
                _outdoorWait[slot] = 0;
                Debug.Log($"[Gameplay] event=outdoor_cooking result=resumed slot={slot} menu={menu}");
            }

            cook.Remaining = Mathf.Max(0f, cook.Remaining - seconds);

            if (cook.Remaining > 0f)
                return;

            StockFinishedSkewer(menu);

            Debug.Log($"[Gameplay] event=outdoor_display result=stocked slot={slot} menu={menu} count={State.SkewerDisplay[menu]}");

            if (cook.Queued > 0)
            {
                cook.Queued--;
                StartSkewer(slot, cook, Skewer(menu));
                Debug.Log($"[Gameplay] event=outdoor_cooking result=started_from_queue slot={slot + 1} menu={menu} count={OutdoorCookCount(slot)}");

                return;
            }

            cook.Started = false;
            cook.NeedsSelection = cook.StaffLoadRemaining == 0;
            _outdoorCompletion[slot] = 1f;
        }

        private void DisplayStaffSkewer(int slot, OutdoorCook cook)
        {
            if (cook.StaffReady == 0)
                return;

            int menu = cook.StaffReadyMenu - 1;
            if (!HasSkewerDisplayRoom(menu))
                return;

            StockFinishedSkewer(menu);
            cook.StaffReady--;
            if (cook.StaffReady == 0)
                cook.StaffReadyMenu = 0;
            Debug.Log($"[Gameplay] event=staff_skewer result=stocked slot={slot + 1} menu={menu} remaining={cook.StaffReady}");
        }

        private void StockFinishedSkewer(int menu)
        {
            State.SkewerDisplay[menu]++;
            MarkDisplayDish(menu);
            DisplayVersion++;
            _sales.PlayBusinessSound(SfxCue.CookReady);
        }

        private void LogOutdoorWait(int slot, int menu, int state, string reason)
        {
            if (_outdoorWait[slot] == state)
                return;

            _outdoorWait[slot] = state;
            Debug.Log($"[Gameplay] event=outdoor_cooking result=waiting slot={slot} menu={menu} reason={reason}");
        }

        public bool HasOrderStock()
        {
            for (int menu = 0; menu < 7; menu++)
                if (IsUnlocked(menu) && (FoodAvailable(menu) > 0 || HasIndoorIngredients(menu)))
                    return true;

            return false;
        }

        private bool HasIndoorIngredients(int menu)
        {
            foreach (RecipeIngredient item in Recipe(menu).Ingredients)
                if (IndoorIngredientCount((int)item.Ingredient) < item.Count)
                    return false;

            return true;
        }

        private int IndoorIngredientCount(int ingredient)
        {
            int count = _inventory.GetStorageCount((IngredientType)ingredient);
            if (State.StaffHand == Inventory.IngredientKey((IngredientType)ingredient) + 1)
                count++;

            if (State.Hand == Inventory.IngredientKey((IngredientType)ingredient))
                count++;

            for (int i = 0; i < State.Food.Length; i++)
                if (State.Food[i] == ingredient + 7)
                    count++;

            return count;
        }

        public bool CanOffer(int menu)
        {
            if (!IsUnlocked(menu))
                return false;

            int[] stock = new int[Inventory.IngredientCount];
            int[] dishes = new int[7];

            for (int i = 0; i < stock.Length; i++)
                stock[i] = IndoorIngredientCount(i);

            for (int i = 0; i < dishes.Length; i++)
                dishes[i] = FoodAvailable(i);

            foreach (KitchenOrder order in State.Orders)
            {
                if (order.Phase < 1 || order.Phase > 3)
                    continue;

                if (dishes[order.Menu] > 0)
                    dishes[order.Menu]--;

                else
                    foreach (RecipeIngredient item in Recipe(order.Menu).Ingredients)
                        stock[(int)item.Ingredient] -= item.Count;
            }

            if (dishes[menu] > 0)
                return true;

            foreach (RecipeIngredient item in Recipe(menu).Ingredients)
                if (stock[(int)item.Ingredient] < item.Count)
                    return false;

            return true;
        }

        private int FoodAvailable(int menu)
        {
            int count = State.Hand == menu + 5 ? 1 : 0;
            if (State.StaffHand == menu + 6)
                count++;

            foreach (int food in State.Food)
                if (food == menu)
                    count++;

            foreach (KitchenCook cook in State.Inside)
                if (cook.Menu == menu && cook.Started)
                    count++;

            return count;
        }

        internal bool HasReadyFood(int menu)
        {
            if (State.Hand == menu + 5 || State.StaffHand == menu + 6 || Array.IndexOf(State.Food, menu) >= 0)
                return true;

            foreach (KitchenCook cook in State.Inside)
                if (cook.Menu == menu && cook.Ready)
                    return true;

            return false;
        }

        private void StartCooking(KitchenCook cook)
        {
            cook.Remaining = Recipe(cook.Menu).CookingSeconds;
            cook.Started = true;

            _sales.PlayBusinessSound(SfxCue.Cook);
            Debug.Log($"[Gameplay] event=kitchen_cooking result=started menu={cook.Menu} seconds={cook.Remaining}");
        }

        private void Advance(KitchenCook cook, float seconds, SfxCue readyCue)
        {
            if (!cook.Started || cook.Remaining <= 0)
                return;

            cook.Remaining = Mathf.Max(0, cook.Remaining - seconds);

            if (cook.Ready)
            {
                _sales.PlayBusinessSound(readyCue);
                Debug.Log($"[Gameplay] event=kitchen_cooking result=ready menu={cook.Menu}");
            }
        }

        private int Need(int menu, int ingredient)
        {
            foreach (RecipeIngredient item in Recipe(menu).Ingredients)
                if ((int)item.Ingredient == ingredient)
                    return item.Count;

            return 0;
        }
    }
}
