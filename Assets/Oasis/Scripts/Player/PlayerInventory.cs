using System;
using System.Collections.Generic;
using UnityEngine;

namespace Oasis
{
    /// <summary>Llaves, monedas y libros publicados del jugador. Monedas y libros se guardan entre partidas.</summary>
    public class PlayerInventory : MonoBehaviour
    {
        public const string LibraryKey = "biblioteca";
        const string CoinsPref = "oasis_monedas";
        const string BooksPref = "oasis_libros";

        public static PlayerInventory Instance { get; private set; }

        public int Coins { get; private set; }
        public IReadOnlyList<string> PublishedBooks => books;
        public event Action Changed;

        readonly HashSet<string> keys = new HashSet<string>();
        readonly int[] potions = new int[PotionInfo.All.Length];

        /// <summary>Poción seleccionada para usar con L1 / Q.</summary>
        public PotionType SelectedPotion { get; private set; } = PotionType.Vida;
        public int PotionCount(PotionType t) => potions[(int)t];

        public void AddPotion(PotionType t)
        {
            potions[(int)t]++;
            if (potions[(int)SelectedPotion] == 0) SelectedPotion = t;
            Notify();
        }

        public void CyclePotion(int dir)
        {
            int start = (int)SelectedPotion;
            for (int i = 1; i <= potions.Length; i++)
            {
                int idx = ((start + dir * i) % potions.Length + potions.Length) % potions.Length;
                if (potions[idx] > 0 || i == potions.Length) { SelectedPotion = (PotionType)idx; break; }
            }
            SynthAudio.Play(SynthAudio.Sound.Switch, 0.4f);
            Notify();
        }

        public bool UseSelectedPotion()
        {
            var t = SelectedPotion;
            if (potions[(int)t] <= 0)
            {
                // Si la elegida está vacía, usa cualquiera que tenga
                bool found = false;
                foreach (var p in PotionInfo.All) if (potions[(int)p] > 0) { t = p; found = true; break; }
                if (!found)
                {
                    OasisHUD.Notify("Sin pociones", "Busca frascos brillantes por el patio o derrota esbirros", NotifyKind.Danger);
                    return false;
                }
            }
            potions[(int)t]--;
            var buffs = GetComponent<PlayerBuffs>();
            if (buffs != null) buffs.Drink(t);
            if (potions[(int)SelectedPotion] == 0) CyclePotionSilently();
            Notify();
            return true;
        }

        void CyclePotionSilently()
        {
            foreach (var p in PotionInfo.All) if (potions[(int)p] > 0) { SelectedPotion = p; return; }
        }
        readonly List<string> books = new List<string>();

        void Awake()
        {
            Instance = this;
            if (GetComponent<PlayerBuffs>() == null) gameObject.AddComponent<PlayerBuffs>();
            Coins = PlayerPrefs.GetInt(CoinsPref, 0);
            string saved = PlayerPrefs.GetString(BooksPref, "");
            if (!string.IsNullOrEmpty(saved)) books.AddRange(saved.Split('|'));
        }

        void Start() => OasisHUD.Instance.RefreshInventory(this);

        public bool HasKey(string id) => keys.Contains(id);

        public void AddKey(string id)
        {
            keys.Add(id);
            Notify();
        }

        public bool UseKey(string id)
        {
            bool had = keys.Remove(id);
            if (had) Notify();
            return had;
        }

        public void AddCoins(int amount)
        {
            Coins += amount;
            PlayerPrefs.SetInt(CoinsPref, Coins);
            Notify();
        }

        /// <summary>Gasta monedas si alcanzan. Devuelve false si no.</summary>
        public bool SpendCoins(int amount)
        {
            if (Coins < amount) return false;
            Coins -= amount;
            PlayerPrefs.SetInt(CoinsPref, Coins);
            Notify();
            return true;
        }

        public void AddPublishedBook(string title)
        {
            if (!books.Contains(title)) books.Add(title);
            PlayerPrefs.SetString(BooksPref, string.Join("|", books));
            Notify();
        }

        void Notify()
        {
            PlayerPrefs.Save();
            Changed?.Invoke();
            OasisHUD.Instance.RefreshInventory(this);
        }
    }
}
