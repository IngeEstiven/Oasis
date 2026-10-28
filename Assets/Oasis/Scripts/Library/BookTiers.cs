using System;
using UnityEngine;

namespace Oasis
{
    /// <summary>Categorías de libros (y de cofres), con los colores de rareza estilo CS.</summary>
    public enum BookTier { Aprendiz = 0, Erudito = 1, Maestro = 2, Sol = 3 }

    public static class BookTiers
    {
        public static readonly BookTier[] All = { BookTier.Aprendiz, BookTier.Erudito, BookTier.Maestro, BookTier.Sol };

        public static string Name(BookTier t)
        {
            switch (t)
            {
                case BookTier.Aprendiz: return "Aprendiz";
                case BookTier.Erudito: return "Erudito";
                case BookTier.Maestro: return "Maestro";
                default: return "Códice del Sol";
            }
        }

        public static string ChestName(BookTier t) => t == BookTier.Sol ? "Cofre del Sol" : $"Cofre del {Name(t)}";

        public static Color Tint(BookTier t)
        {
            switch (t)
            {
                case BookTier.Aprendiz: return new Color(0.29f, 0.41f, 1f);   // azul
                case BookTier.Erudito: return new Color(0.53f, 0.28f, 1f);    // morado
                case BookTier.Maestro: return new Color(0.84f, 0.18f, 0.9f);  // rosa
                default: return new Color(1f, 0.78f, 0.15f);                  // dorado
            }
        }

        public static string Hex(BookTier t) => "#" + ColorUtility.ToHtmlStringRGB(Tint(t));
        public static string Colored(BookTier t, string text) => $"<color={Hex(t)}>{text}</color>";

        /// <summary>Libros buenos que hay que leer para pasar de categoría.</summary>
        public static int GoodBooks(BookTier t) => t == BookTier.Sol ? 1 : 3;

        /// <summary>Libros malos (mímicos) que hay mezclados.</summary>
        public static int Decoys(BookTier t)
        {
            switch (t)
            {
                case BookTier.Aprendiz: return 5;
                case BookTier.Erudito: return 6;
                case BookTier.Maestro: return 7;
                default: return 0;
            }
        }

        public static int ChestPrice(BookTier t)
        {
            switch (t)
            {
                case BookTier.Aprendiz: return 15;
                case BookTier.Erudito: return 35;
                case BookTier.Maestro: return 70;
                default: return 150;
            }
        }

        /// <summary>Probabilidad de que el cofre salga vacío.</summary>
        public static float NothingChance(BookTier t)
        {
            switch (t)
            {
                case BookTier.Aprendiz: return 0.30f;
                case BookTier.Erudito: return 0.22f;
                case BookTier.Maestro: return 0.15f;
                default: return 0f;
            }
        }

        /// <summary>Monedas por libro bueno: entre 1 y 2 veces el precio del cofre (siempre alcanza para uno).</summary>
        public static int RollBookReward(BookTier t)
        {
            int p = ChestPrice(t);
            int v = UnityEngine.Random.Range(p, p * 2 + 1);
            return Mathf.Max(p, Mathf.RoundToInt(v / 5f) * 5);
        }
    }

    /// <summary>Progreso del jugador en las categorías (dura la partida).</summary>
    public static class LibraryProgress
    {
        /// <summary>Categoría más alta desbloqueada (-1 = ninguna todavía).</summary>
        public static int Unlocked { get; private set; } = -1;
        public static event Action Changed;

        public static bool IsUnlocked(BookTier t) => (int)t <= Unlocked;

        public static void Unlock(BookTier t)
        {
            if ((int)t <= Unlocked) return;
            Unlocked = (int)t;
            Changed?.Invoke();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Unlocked = -1;
            Changed = null;
        }
    }
}

namespace Oasis
{
    /// <summary>
    /// Ideas de investigación "abandonadas" del CRAI. Cada categoría es una idea;
    /// sus libros buenos son fragmentos. Al llegar al 100% de avance la idea se publica.
    /// </summary>
    public static class ResearchIdeas
    {
        public static string Title(BookTier t)
        {
            switch (t)
            {
                case BookTier.Aprendiz: return "Detector de plagas en cultivos con visión artificial";
                case BookTier.Erudito: return "Red de sensores para medir el aire del campus";
                case BookTier.Maestro: return "Algoritmo de rutas para el transporte de Tunja";
                default: return "El Códice del Sol: el archivo de todas las ideas";
            }
        }

        public static string Short(BookTier t)
        {
            switch (t)
            {
                case BookTier.Aprendiz: return "Detector de plagas";
                case BookTier.Erudito: return "Sensores del aire";
                case BookTier.Maestro: return "Rutas de Tunja";
                default: return "Códice del Sol";
            }
        }

        static readonly string[][] fragments =
        {
            new[] { "Fragmento I: Fotos de las hojas", "Fragmento II: Entrenar el modelo", "Fragmento III: Alerta al agricultor", "Fragmento IV: Mapa de la finca" },
            new[] { "Fragmento I: Sensores y antenas", "Fragmento II: Envío de lecturas", "Fragmento III: Panel de calidad del aire", "Fragmento IV: Alertas por correo" },
            new[] { "Fragmento I: El grafo de paradas", "Fragmento II: Camino más corto", "Fragmento III: Horarios de buses", "Fragmento IV: Simulación de demanda" },
        };

        public static string Fragment(BookTier t, int index)
        {
            if (t == BookTier.Sol) return "Códice del Sol";
            var f = fragments[(int)t];
            return f[index % f.Length];
        }

        /// <summary>% de avance que da un fragmento resuelto (aleatorio). Con 3 fragmentos siempre se llega al 100%.</summary>
        public static int RollProgress() => UnityEngine.Random.Range(34, 51);
    }
}
