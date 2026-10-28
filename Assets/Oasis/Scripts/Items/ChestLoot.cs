using System.Collections.Generic;
using UnityEngine;

namespace Oasis
{
    /// <summary>Mejoras permanentes de la partida (las dan los cofres).</summary>
    public static class PlayerUpgrades
    {
        public static float DamageMult { get; private set; } = 1f;
        public static float CooldownSpeed { get; private set; } = 1f;
        public static float BonusHealth { get; private set; }
        public static bool GoldenWeapons { get; private set; }

        public static void AddDamage(float pct) => DamageMult += pct;
        public static void AddCooldown(float pct) => CooldownSpeed += pct;

        public static void AddHealth(float amount)
        {
            BonusHealth += amount;
            if (PlayerHealth.Instance != null) PlayerHealth.Instance.AddMaxHealth(amount);
        }

        public static void MakeGolden()
        {
            GoldenWeapons = true;
            DamageMult += 0.15f;
            var pc = Object.FindAnyObjectByType<PlayerCombat>();
            if (pc != null) pc.ApplyGoldenSkin();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            DamageMult = 1f;
            CooldownSpeed = 1f;
            BonusHealth = 0f;
            GoldenWeapons = false;
        }
    }

    public enum LootKind { Nada, Pociones, Monedas, Danio, Vida, Enfriamiento, Definitiva, ArmaDorada }

    /// <summary>Un premio de cofre. Rareza: 0 = nada (gris), 1 azul, 2 morado, 3 rosa, 4 rojo, 5 dorado.</summary>
    public struct LootItem
    {
        public LootKind kind;
        public float amount;
        public int rarity;
        public float weight;

        public string Name
        {
            get
            {
                switch (kind)
                {
                    case LootKind.Nada: return "Nada";
                    case LootKind.Pociones: return amount <= 1 ? "Poción" : $"{amount:0} pociones";
                    case LootKind.Monedas: return $"{amount:0} monedas";
                    case LootKind.Danio: return $"+{amount * 100f:0}% de daño";
                    case LootKind.Vida: return $"+{amount:0} de vida máxima";
                    case LootKind.Enfriamiento: return $"Habilidades {amount * 100f:0}% más rápidas";
                    case LootKind.Definitiva: return "Definitiva cargada";
                    default: return "Armas doradas";
                }
            }
        }

        /// <summary>Texto grande de la tarjeta de la ruleta.</summary>
        public string Big
        {
            get
            {
                switch (kind)
                {
                    case LootKind.Nada: return "X";
                    case LootKind.Pociones: return $"x{amount:0}";
                    case LootKind.Monedas: return $"{amount:0}";
                    case LootKind.Danio: return $"+{amount * 100f:0}%";
                    case LootKind.Vida: return $"+{amount:0}";
                    case LootKind.Enfriamiento: return $"-{amount * 100f:0}%";
                    case LootKind.Definitiva: return "MAX";
                    default: return "ORO";
                }
            }
        }

        public string Category
        {
            get
            {
                switch (kind)
                {
                    case LootKind.Nada: return "Cofre vacío";
                    case LootKind.Pociones: return "Pociones";
                    case LootKind.Monedas: return "Monedas";
                    case LootKind.Danio: return "Mejora de daño";
                    case LootKind.Vida: return "Mejora de vida";
                    case LootKind.Enfriamiento: return "Mejora de enfriamiento";
                    case LootKind.Definitiva: return "Carga solar";
                    default: return "Reliquia legendaria";
                }
            }
        }
    }

    /// <summary>Tablas de premios de cada cofre (estilo cajas del CS).</summary>
    public static class ChestLoot
    {
        static LootItem L(LootKind k, float amount, int rarity, float weight) =>
            new LootItem { kind = k, amount = amount, rarity = rarity, weight = weight };

        public static readonly LootItem Nothing = L(LootKind.Nada, 0, 0, 0);

        public static List<LootItem> Table(BookTier t)
        {
            switch (t)
            {
                case BookTier.Aprendiz:
                    return new List<LootItem>
                    {
                        L(LootKind.Pociones, 1, 1, 34), L(LootKind.Monedas, 10, 1, 18), L(LootKind.Monedas, 25, 2, 10),
                        L(LootKind.Danio, 0.05f, 2, 13), L(LootKind.Vida, 10, 2, 13), L(LootKind.Enfriamiento, 0.05f, 3, 8),
                        L(LootKind.Pociones, 2, 3, 3), L(LootKind.Definitiva, 1, 4, 1),
                    };
                case BookTier.Erudito:
                    return new List<LootItem>
                    {
                        L(LootKind.Pociones, 2, 1, 26), L(LootKind.Monedas, 30, 1, 16), L(LootKind.Monedas, 70, 3, 6),
                        L(LootKind.Danio, 0.08f, 2, 15), L(LootKind.Vida, 15, 2, 14), L(LootKind.Enfriamiento, 0.08f, 3, 10),
                        L(LootKind.Definitiva, 1, 3, 9), L(LootKind.Pociones, 3, 4, 4),
                    };
                case BookTier.Maestro:
                    return new List<LootItem>
                    {
                        L(LootKind.Pociones, 3, 2, 22), L(LootKind.Monedas, 60, 2, 15), L(LootKind.Monedas, 150, 4, 5),
                        L(LootKind.Danio, 0.12f, 3, 15), L(LootKind.Vida, 25, 3, 15), L(LootKind.Enfriamiento, 0.12f, 3, 11),
                        L(LootKind.Definitiva, 1, 3, 12), L(LootKind.ArmaDorada, 1, 5, 2),
                    };
                default:
                    return new List<LootItem>
                    {
                        L(LootKind.Pociones, 5, 3, 16), L(LootKind.Monedas, 300, 4, 12), L(LootKind.Danio, 0.2f, 4, 20),
                        L(LootKind.Vida, 40, 4, 20), L(LootKind.Enfriamiento, 0.2f, 4, 18), L(LootKind.ArmaDorada, 1, 5, 14),
                    };
            }
        }

        /// <summary>Saca un premio (o nada, según la probabilidad del cofre).</summary>
        public static LootItem Roll(BookTier t)
        {
            if (Random.value < BookTiers.NothingChance(t)) return Nothing;
            var table = Table(t);
            if (PlayerUpgrades.GoldenWeapons) table.RemoveAll(i => i.kind == LootKind.ArmaDorada);
            float total = 0f;
            foreach (var i in table) total += i.weight;
            float r = Random.value * total;
            foreach (var i in table)
            {
                if (r < i.weight) return i;
                r -= i.weight;
            }
            return table[table.Count - 1];
        }

        /// <summary>Entrega el premio al jugador.</summary>
        public static void Grant(LootItem item)
        {
            var inv = PlayerInventory.Instance;
            switch (item.kind)
            {
                case LootKind.Nada:
                    OasisHUD.Notify("Cofre vacío", "Consigue más libros para obtener más", NotifyKind.Danger);
                    break;
                case LootKind.Pociones:
                    if (inv != null) for (int i = 0; i < Mathf.RoundToInt(item.amount); i++) inv.AddPotion(PotionInfo.Random());
                    OasisHUD.Notify(item.Name, "Úsalas con L1 / Q", NotifyKind.Item);
                    break;
                case LootKind.Monedas:
                    if (inv != null) inv.AddCoins(Mathf.RoundToInt(item.amount));
                    OasisHUD.Notify($"+{item.amount:0} monedas", "Del cofre", NotifyKind.Coin);
                    break;
                case LootKind.Danio:
                    PlayerUpgrades.AddDamage(item.amount);
                    OasisHUD.Notify(item.Name, "Mejora permanente", NotifyKind.Success);
                    break;
                case LootKind.Vida:
                    PlayerUpgrades.AddHealth(item.amount);
                    OasisHUD.Notify(item.Name, "Mejora permanente", NotifyKind.Success);
                    break;
                case LootKind.Enfriamiento:
                    PlayerUpgrades.AddCooldown(item.amount);
                    OasisHUD.Notify(item.Name, "Mejora permanente", NotifyKind.Success);
                    break;
                case LootKind.Definitiva:
                    var pc = Object.FindAnyObjectByType<PlayerCombat>();
                    if (pc != null) pc.FillUltimate();
                    OasisHUD.Notify(item.Name, "Pulsa R / Cuadrado", NotifyKind.Success);
                    break;
                case LootKind.ArmaDorada:
                    PlayerUpgrades.MakeGolden();
                    OasisHUD.Notify("¡ARMAS DORADAS!", "Reliquia legendaria · +15% de daño", NotifyKind.Item);
                    break;
            }
        }

        public static Color RarityColor(int rarity)
        {
            switch (rarity)
            {
                case 0: return new Color(0.45f, 0.45f, 0.48f);
                case 1: return new Color(0.29f, 0.41f, 1f);
                case 2: return new Color(0.53f, 0.28f, 1f);
                case 3: return new Color(0.84f, 0.18f, 0.9f);
                case 4: return new Color(0.92f, 0.29f, 0.29f);
                default: return new Color(1f, 0.78f, 0.15f);
            }
        }
    }
}
