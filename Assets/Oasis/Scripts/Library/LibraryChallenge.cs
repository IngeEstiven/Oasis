using System.Collections.Generic;
using UnityEngine;

namespace Oasis
{
    /// <summary>
    /// "Archivos Perdidos": una biblioteca-dimensión paralela del CRAI.
    ///  · Cada categoría (Aprendiz → Erudito → Maestro) es una IDEA DE INVESTIGACIÓN abandonada.
    ///    Sus libros buenos son fragmentos; los malos pueden ser mímicos.
    ///  · Los libros se MATERIALIZAN con cierta probabilidad en los estantes (no siempre los mismos).
    ///  · El BIBLIOTECARIO dice la SECCIÓN de cada fragmento (nunca el título exacto) y vende ayudas.
    ///  · Libro malo → monstruo según el RIESGO de la sección (variable aleatoria). Pierdes un intento.
    ///  · Fragmento resuelto → monedas + % de AVANCE aleatorio. Al 100% la idea se PUBLICA en la vitrina.
    ///  · Al final, el Códice del Sol despierta al Archivista.
    /// </summary>
    public class LibraryChallenge : MonoBehaviour
    {
        enum State { Inactive, Searching, Fighting, Quiz, Boss, Completed }

        [Header("Reto")]
        public string challengeName = "Archivos Perdidos";
        public int attempts = 3;
        [Tooltip("(Ya no se usa: cada categoría define cuántos libros hay.)")]
        public int bookCount = 6;
        [Tooltip("Segundos para responder el ejercicio.")]
        public float quizSeconds = 40f;

        [Header("Lugar")]
        [Tooltip("Puntos donde aparecen los libros. Si está vacío se buscan solos alrededor de este objeto.")]
        public Transform[] spawnPoints;
        [Tooltip("Radio para buscar sitios automáticamente.")]
        public float autoRadius = 10f;
        [Tooltip("La puerta de entrada (para dar la pista de izquierda/derecha). Se rellena sola.")]
        public Transform entrance;

        [Header("Archivos Perdidos")]
        [Tooltip("Probabilidad de que cada libro malo se materialice en su estante.")]
        [Range(0f, 1f)] public float materializeChance = 0.7f;

        public bool AcceptingBooks => state == State.Searching;
        public BookTier CurrentTier => tier;
        public ChallengeBook DebugCorrectBook => good.Find(b => b != null);
        public ChallengeBook DebugWrongBook => books.Find(b => b != null && !good.Contains(b));

        State state = State.Inactive;
        BookTier tier;
        int attemptsLeft, found;
        bool failedRound;
        readonly List<ChallengeBook> books = new List<ChallengeBook>();
        readonly List<ChallengeBook> good = new List<ChallengeBook>();
        readonly Dictionary<ChallengeBook, string> hints = new Dictionary<ChallengeBook, string>();
        readonly List<Minion> mimics = new List<Minion>();
        Material paperMat;
        LibrarySections sections;
        Librarian librarian;
        int progress;
        bool briefed;

        static readonly (string name, Color color)[] Covers =
        {
            ("carmesí", new Color(0.62f, 0.07f, 0.09f)),
            ("esmeralda", new Color(0.05f, 0.45f, 0.22f)),
            ("zafiro", new Color(0.1f, 0.2f, 0.62f)),
            ("ámbar", new Color(0.85f, 0.48f, 0.05f)),
            ("amatista", new Color(0.42f, 0.14f, 0.58f)),
            ("ébano", new Color(0.08f, 0.07f, 0.07f)),
        };

        static readonly (string letter, string riddle)[] Letters =
        {
            ("Σ", "la letra que todo lo suma"),
            ("Δ", "la letra del cambio"),
            ("π", "la letra que nunca termina de escribirse"),
            ("λ", "la letra de las funciones sin nombre"),
            ("Ω", "la letra con la que todo termina"),
            ("φ", "la letra de la proporción áurea"),
        };

        static readonly string[] Titles =
        {
            "Códice de los Algoritmos Perdidos", "Manual del Ingeniero Arcano", "Teoremas del Templo del Sol",
            "Bitácora del Guardián", "Grimorio de Estructuras de Datos", "El Arte del Código Eterno",
            "Compendio de Lógica Rúnica", "Crónicas de la Ciudad del Sol", "Tratado de los Números Infinitos",
            "Memorias del Golem", "Cartografía de las Torres", "Leyes de la Proporción Áurea",
            "Cantares del Compilador", "El Libro de los Punteros", "Atlas de Grafos Olvidados",
        };

        void Awake()
        {
            paperMat = OasisMaterials.Lit(new Color(0.93f, 0.89f, 0.78f));
        }

        // ------------------------------------------------------------------

        /// <summary>Empieza el reto (lo llama la puerta con llave al abrirse).</summary>
        public void Begin(Transform entranceDoor)
        {
            if (state != State.Inactive) return;
            if (entranceDoor != null) entrance = entranceDoor;
            if (challengeName == "El Archivo Perdido") challengeName = "Archivos Perdidos";
            SetupArchive();
            OasisHUD.Notify(challengeName, "Una dimensión paralela del CRAI. Rescata las ideas perdidas, guardián.", NotifyKind.Info);
            StartTier(BookTier.Aprendiz);
        }

        void StartTier(BookTier t)
        {
            tier = t;
            found = 0;
            progress = 0;
            briefed = t == BookTier.Sol;
            attemptsLeft = attempts;
            LibraryProgress.Unlock(t == BookTier.Sol ? BookTier.Maestro : t);
            string sub = t == BookTier.Sol ? "Un libro legendario ha despertado" : $"Idea perdida: {ResearchIdeas.Title(t)}";
            OasisHUD.Instance.ShowBanner(BookTiers.Name(t).ToUpperInvariant(), sub, 3.5f);
            if (librarian != null) librarian.SetNews(t != BookTier.Sol);
            SpawnBooks();
        }

        /// <summary>Secciones con sus carteles, el bibliotecario y la vitrina (una sola vez).</summary>
        void SetupArchive()
        {
            if (sections != null) return;
            Vector3 c = Center();
            Vector3 e = entrance != null ? entrance.position : c - transform.forward * autoRadius;
            sections = new LibrarySections(c, e, autoRadius);
            var root = new GameObject("Archivo_Secciones").transform;
            root.SetParent(transform, true);
            sections.Build(root);

            // Bibliotecario y vitrina justo al entrar, uno a cada lado
            Vector3 fwd = c - e;
            fwd.y = 0f;
            fwd = fwd.sqrMagnitude > 0.01f ? fwd.normalized : Vector3.forward;
            Vector3 right = Vector3.Cross(Vector3.up, fwd);
            if (FindFloor(e, fwd, right, 2.2f, out var lp))
                librarian = Librarian.Spawn(this, lp, Quaternion.LookRotation(-fwd + right * 0.3f));
            if (FindFloor(e, fwd, -right, 2.6f, out var sp, 1.1f))
                IdeaShowcase.Spawn(sp, Quaternion.LookRotation(right));
            Debug.Log($"<b>[Oasis]</b> Archivo listo: bibliotecario en {(librarian != null ? librarian.transform.position.ToString() : "—")}, " +
                      $"vitrina en {(IdeaShowcase.Instance != null ? IdeaShowcase.Instance.transform.position.ToString() : "—")}, entrada {e}, centro {c}.", this);
        }

        /// <summary>Busca suelo libre cerca de la entrada (avanzando hacia dentro si hay algo en medio).</summary>
        bool FindFloor(Vector3 entrancePos, Vector3 fwd, Vector3 side, float sideDist, out Vector3 result, float radius = 0.6f)
        {
            int mask = ~(1 << 2);
            for (int i = 0; i < 10; i++)
            {
                float depth = 3f + i * 0.8f;
                float sd = sideDist * (i % 2 == 0 ? 1f : 0.6f);
                Vector3 p = entrancePos + fwd * depth + side * sd + Vector3.up * 2.5f;
                if (!Physics.Raycast(p, Vector3.down, out var hit, 5f, mask, QueryTriggerInteraction.Ignore)) continue;
                if (Physics.CheckCapsule(hit.point + Vector3.up * (radius + 0.15f), hit.point + Vector3.up * 2f, radius, mask, QueryTriggerInteraction.Ignore)) continue;
                result = hit.point;
                return true;
            }
            result = Center();
            return false;
        }

        void SpawnBooks()
        {
            foreach (var b in books) if (b != null) b.Dismiss();
            books.Clear();
            good.Clear();
            hints.Clear();
            failedRound = false;

            if (tier == BookTier.Sol)
            {
                SpawnCodex();
                return;
            }

            int needGood = BookTiers.GoodBooks(tier) - found;
            // Cada libro malo tiene una probabilidad de materializarse (variable aleatoria)
            int maxDecoys = BookTiers.Decoys(tier);
            int decoys = 0;
            for (int i = 0; i < maxDecoys; i++) if (Random.value < materializeChance) decoys++;
            decoys = Mathf.Max(1, decoys);
            var spots = sections != null ? SpreadSpots(needGood, needGood + decoys) : GetSpots(needGood + decoys);
            if (spots.Count == 0)
            {
                Debug.LogWarning("LibraryChallenge: no encontré sitios para los libros.", this);
                return;
            }
            decoys = Mathf.Clamp(spots.Count - needGood, 0, decoys);
            needGood = Mathf.Min(needGood, spots.Count);

            // Parejas (color, letra) únicas. Los malos comparten color o letra con algún bueno,
            // así hay que leer la pista con calma.
            var pairs = new List<(int c, int l)>();
            int guard = 0;
            while (pairs.Count < needGood && guard++ < 300)
            {
                var p = (Random.Range(0, Covers.Length), Random.Range(0, Letters.Length));
                bool clash = pairs.Exists(q => q.Item1 == p.Item1 || q.Item2 == p.Item2);
                if (!clash) pairs.Add(p);
            }
            guard = 0;
            while (pairs.Count < needGood + decoys && guard++ < 300)
            {
                var g = pairs[Random.Range(0, needGood)];
                var p = Random.value < 0.5f ? (g.c, Random.Range(0, Letters.Length)) : (Random.Range(0, Covers.Length), g.l);
                if (Random.value < 0.25f) p = (Random.Range(0, Covers.Length), Random.Range(0, Letters.Length));
                if (!pairs.Contains(p)) pairs.Add(p);
            }

            var titles = new List<string>(Titles);
            Shuffle(titles);
            if (sections == null) Shuffle(spots);
            Color tierColor = BookTiers.Tint(tier);

            for (int i = 0; i < pairs.Count && i < spots.Count; i++)
            {
                var (c, l) = pairs[i];
                Vector3 pos = spots[i];
                Vector3 look = Center() - pos;
                look.y = 0f;
                var rot = look.sqrMagnitude > 0.01f ? Quaternion.LookRotation(look) : Quaternion.identity;
                string bookTitle = i < needGood ? ResearchIdeas.Fragment(tier, found + i) : titles[i % titles.Count];
                var book = ChallengeBook.Create(this, pos, rot, bookTitle, Covers[c].name, Covers[c].color,
                                                Letters[l].letter, 0.25f + 0.15f * i, tierColor);
                ParticleFx.Burst(pos, tierColor, 18, 2.5f, 0.2f, 0.6f);
                books.Add(book);
                if (i < needGood) good.Add(book);
            }
            foreach (var b in good)
            {
                int c = System.Array.FindIndex(Covers, x => x.name == b.ColorName);
                int l = System.Array.FindIndex(Letters, x => x.letter == b.Letter);
                var sec = sections != null ? sections.Of(b.transform.position) : null;
                string where = sec != null ? $"<color=#ffd166>{sec.name}</color> ({sec.where})" : Location(b.transform.position);
                hints[b] = $"{where} · tapa <color=#ffd166>{Covers[c].name}</color> · lleva <color=#ffd166>{Letters[l].riddle}</color>";
            }
            OasisHUD.Notify("Libros materializados", $"{books.Count} libros aparecieron en los estantes", NotifyKind.Book);

            state = State.Searching;
            RefreshObjective();
        }

        void SpawnCodex()
        {
            Vector3 c = Center();
            float floorY = c.y;
            if (Physics.Raycast(c + Vector3.up * 1.5f, Vector3.down, out var hit, 6f, ~(1 << 2), QueryTriggerInteraction.Ignore))
                floorY = hit.point.y;
            Vector3 pos = new Vector3(c.x, floorY + 1.6f, c.z);
            var look = entrance != null ? entrance.position - pos : Vector3.forward;
            look.y = 0f;
            var gold = BookTiers.Tint(BookTier.Sol);
            var book = ChallengeBook.Create(this, pos, Quaternion.LookRotation(look.sqrMagnitude > 0.01f ? look : Vector3.forward),
                                            "Códice del Sol", "dorado", new Color(0.75f, 0.55f, 0.1f), "Ω", 0.3f, gold, true);
            books.Add(book);
            good.Add(book);
            hints[book] = "Brilla en el <color=#ffd166>centro de la sala</color>, sobre un haz de luz dorada. " +
                          "Dicen que su guardián no dejará que te lo lleves sin pelear…";
            ParticleFx.Pillar(new Vector3(c.x, floorY, c.z), gold, 5f, 80, 0.8f);
            SynthAudio.Play(SynthAudio.Sound.Ultimate, 0.6f, 0.8f);
            state = State.Searching;
            RefreshObjective();
        }

        // ------------------------------------------------------------------
        // Elegir libro

        public void OnBookChosen(ChallengeBook book)
        {
            if (state != State.Searching) return;

            if (book.Legendary)
            {
                StartArchivist(book);
                return;
            }

            if (good.Contains(book))
            {
                state = State.Quiz;
                var q = ChallengeQuestions.Random((int)tier, out int correctIndex);
                ChallengeUI.Instance.Show(q, correctIndex, book.Title, quizSeconds, ok => OnQuizResult(book, ok));
                return;
            }

            // Libro malo: el monstruo aparece según el riesgo de la sección
            books.Remove(book);
            Vector3 pos = book.transform.position;
            var sec = sections != null ? sections.Of(pos) : null;
            float risk = sec != null ? sec.risk : 1f;
            book.Explode();
            attemptsLeft--;
            if (Random.value < risk)
            {
                ImpactFrame.Play(0.35f, new Color(0.6f, 0.3f, 1f));
                var pl = PlayerHealth.Instance;
                Vector3 away = pl != null ? pos - pl.transform.position : Vector3.zero;
                away.y = 0f;
                SpawnMimic(pos + (away.sqrMagnitude > 0.01f ? away.normalized * 1.2f : Vector3.zero));
                OasisHUD.Notify("¡Libro equivocado!", $"Despertó un guardián del conocimiento perdido (riesgo {risk * 100f:0}%) · Intentos: {attemptsLeft}", NotifyKind.Danger);
            }
            else
            {
                OasisHUD.Notify("Libro equivocado", $"Solo polvo… esta vez no despertó nada (riesgo {risk * 100f:0}%) · Intentos: {attemptsLeft}", NotifyKind.Info);
                if (attemptsLeft > 0)
                {
                    RefreshObjective();
                    return;
                }
            }
            AfterMistake();
        }

        void OnQuizResult(ChallengeBook book, bool ok)
        {
            if (!ok)
            {
                attemptsLeft--;
                if (book != null) SpawnMimic(book.transform.position + book.transform.forward * 1.5f);
                OasisHUD.Notify("Respuesta incorrecta", $"El libro se defiende · Intentos restantes: {attemptsLeft}", NotifyKind.Danger);
                AfterMistake();
                return;
            }

            found++;
            int reward = BookTiers.RollBookReward(tier);
            int gain = ResearchIdeas.RollProgress();
            progress = Mathf.Min(100, progress + gain);
            string title = book.Title;
            Vector3 p = book.transform.position;
            books.Remove(book);
            good.Remove(book);
            hints.Remove(book);
            book.Publish();

            ImpactFrame.Play(0.5f, new Color(1f, 0.85f, 0.4f));
            CoinShower.Spawn(p + Vector3.up * 0.5f, reward);
            var inv = PlayerInventory.Instance;
            if (inv != null) inv.AddPublishedBook(title);

            int total = BookTiers.GoodBooks(tier);
            OasisHUD.Notify("Fragmento restaurado", $"«{title}»  ·  +{gain}% → avance {progress}%", NotifyKind.Book);
            Juice.Delay(0.9f, () => OasisHUD.Notify($"+{reward} monedas",
                $"Alcanza para un {BookTiers.ChestName(tier)} ({BookTiers.ChestPrice(tier)})", NotifyKind.Coin));

            if (progress >= 100 || found >= total) TierComplete();
            else
            {
                state = State.Searching;
                RefreshObjective();
            }
        }

        void AfterMistake()
        {
            if (attemptsLeft <= 0)
            {
                failedRound = true;
                OasisHUD.Notify("Sin intentos", "¡El archivo entero despierta!", NotifyKind.Danger);
                Vector3 c = Center();
                for (int i = 0; i < 2; i++)
                    SpawnMimic(c + Quaternion.Euler(0f, i * 180f + 45f, 0f) * Vector3.forward * 2.5f);
            }
            state = State.Fighting;
            RefreshObjective();
        }

        void Update()
        {
            if (state != State.Fighting) return;
            mimics.RemoveAll(m => m == null || m.IsDead);
            if (mimics.Count > 0) return;

            if (failedRound)
            {
                attemptsLeft = attempts;
                OasisHUD.Notify("El archivo se reordena", "Libros nuevos y pistas nuevas. Los que ya leíste cuentan.", NotifyKind.Info);
                SpawnBooks();
            }
            else
            {
                state = State.Searching;
                RefreshObjective();
            }
        }

        void TierComplete()
        {
            state = State.Completed;
            foreach (var b in books) if (b != null) b.Dismiss();
            books.Clear();
            good.Clear();

            var done = tier;
            var next = (BookTier)((int)tier + 1);
            PublishIdea(done);
            OasisHUD.Notify("¡Reto completado!", $"Categoría {BookTiers.Name(done)}", NotifyKind.Success);
            if (next != BookTier.Sol) LibraryProgress.Unlock(next);
            Juice.Delay(1.2f, () => OasisHUD.Notify(
                next == BookTier.Sol ? "¡Libro legendario desbloqueado!" : $"Categoría {BookTiers.Name(next)} desbloqueada",
                next == BookTier.Sol ? "Busca el Códice del Sol" : $"Nuevos cofres en la bóveda: {BookTiers.ChestName(next)}",
                NotifyKind.Item));
            OasisHUD.Instance.SetObjective($"{BookTiers.Name(done)} completado",
                $"«{ResearchIdeas.Title(done)}» llegó al 100% y se publicó en la <color=#ffd166>vitrina del CRAI</color>.\n" +
                "Gasta tus monedas en la <color=#ffd166>bóveda de cofres</color> o sigue con la siguiente idea.");
            Juice.Delay(3.5f, () => { if (this != null) StartTier(next); });
        }

        void PublishIdea(BookTier t)
        {
            string idea = ResearchIdeas.Title(t);
            var inv = PlayerInventory.Instance;
            if (inv != null) inv.AddPublishedBook(idea);
            if (IdeaShowcase.Instance != null) IdeaShowcase.Instance.Publish(t);
            Juice.Delay(0.6f, () => OasisHUD.Notify("¡Idea publicada al 100%!", $"«{idea}» ya está en la vitrina del CRAI", NotifyKind.Book));
        }

        // ------------------------------------------------------------------
        // Bibliotecario

        public struct LibrarianInfo
        {
            public bool active, canBuy;
            public string message, ideaTitle, hints;
            public int progress, hintPrice, lampPrice;
        }

        public LibrarianInfo GetLibrarianInfo()
        {
            var info = new LibrarianInfo();
            if (state == State.Inactive) { info.message = "El Archivo duerme… vuelve cuando la puerta esté abierta."; return info; }
            if (state == State.Boss) { info.message = "¡El Archivista despertó! Derrótalo y el Códice del Sol será tuyo."; return info; }
            if (state == State.Completed && tier == BookTier.Sol) { info.message = "Has restaurado todas las ideas perdidas, guardián. El CRAI te lo agradece."; return info; }
            if (tier == BookTier.Sol)
            {
                info.message = "El Códice del Sol brilla en el centro de la sala. Ten cuidado: su guardián no te lo dejará fácil.";
                return info;
            }
            info.active = true;
            info.ideaTitle = ResearchIdeas.Title(tier);
            info.progress = progress;
            int price = BookTiers.ChestPrice(tier);
            info.hintPrice = price;
            info.lampPrice = Mathf.RoundToInt(price * 1.6f / 5f) * 5;
            info.canBuy = state == State.Searching && good.Exists(b => b != null);
            string h = "Los fragmentos que faltan están en:";
            int n = 1;
            foreach (var b in good) if (b != null && hints.TryGetValue(b, out var line)) h += $"\n {n++}. {line}";
            if (n == 1) h = state == State.Fighting ? "Primero acaba con los monstruos que despertaste." : "Ya no quedan fragmentos en los estantes.";
            info.hints = h;
            return info;
        }

        public void MarkBriefed()
        {
            if (briefed) return;
            briefed = true;
            RefreshObjective();
        }

        /// <summary>Atajo: un rayo de luz sobre un fragmento durante 12 s.</summary>
        public bool BuyExactHint()
        {
            var target = good.Find(b => b != null);
            var inv = PlayerInventory.Instance;
            int price = BookTiers.ChestPrice(tier);
            if (target == null || inv == null || !inv.SpendCoins(price)) return false;
            target.ShowBeam(12f);
            OasisHUD.Notify("Pista exacta", "Sigue el rayo de luz durante 12 segundos", NotifyKind.Item);
            return true;
        }

        /// <summary>Atajo: los libros malos brillan en rojo durante 15 s.</summary>
        public bool BuyTruthLamp()
        {
            var inv = PlayerInventory.Instance;
            int price = Mathf.RoundToInt(BookTiers.ChestPrice(tier) * 1.6f / 5f) * 5;
            if (inv == null || !inv.SpendCoins(price)) return false;
            foreach (var b in books) if (b != null && !good.Contains(b)) b.RevealEvil(15f);
            OasisHUD.Notify("Lámpara de la verdad", "Los libros que brillan en rojo son trampas (15 s)", NotifyKind.Item);
            return true;
        }

        // ------------------------------------------------------------------
        // Códice del Sol y el Archivista

        void StartArchivist(ChallengeBook codex)
        {
            state = State.Boss;
            Vector3 p = codex.transform.position;
            books.Remove(codex);
            good.Remove(codex);
            codex.Publish();
            OasisHUD.Instance.SetObjective("¡El Archivista!", "Derrota al guardián del Códice del Sol.");
            Juice.Delay(1.6f, () =>
            {
                if (this == null) return;
                ArchivistBoss.Spawn(this, p, Center(), autoRadius);
            });
        }

        /// <summary>Debug: da por leída la categoría actual (con sus monedas).</summary>
        public void DebugCompleteTier()
        {
            if (state == State.Inactive) { Begin(entrance); return; }
            if (tier == BookTier.Sol)
            {
                var codex = good.Find(b => b != null);
                if (state == State.Searching && codex != null) StartArchivist(codex);
                return;
            }
            var inv = PlayerInventory.Instance;
            if (inv != null) inv.AddCoins(BookTiers.ChestPrice(tier) * (BookTiers.GoodBooks(tier) - found));
            found = BookTiers.GoodBooks(tier);
            TierComplete();
        }

        /// <summary>Lo llama el Archivista al morir.</summary>
        public void OnArchivistDefeated(Vector3 groundPos)
        {
            state = State.Completed;
            LibraryProgress.Unlock(BookTier.Sol);
            PublishIdea(BookTier.Sol);
            GoldBag.Spawn(groundPos, Random.Range(180, 261));
            OasisHUD.Notify("¡Reto completado!", challengeName + " · Códice del Sol", NotifyKind.Success);
            Juice.Delay(0.9f, () => OasisHUD.Notify("Libro publicado", "«Códice del Sol»", NotifyKind.Book));
            Juice.Delay(1.8f, () => OasisHUD.Notify("¡Cofre del Sol desbloqueado!", "Recoge la bolsa de oro y ve a la bóveda", NotifyKind.Item));
            OasisHUD.Instance.SetObjective("¡Archivo dominado!",
                "Recoge la <color=#ffd166>bolsa de oro</color> y ábrete un <color=#ffd166>Cofre del Sol</color> en la bóveda.");
        }

        /// <summary>Si el jugador cae contra el Archivista, el Códice vuelve a su sitio.</summary>
        public void OnArchivistReset()
        {
            if (state != State.Boss) return;
            OasisHUD.Notify("El Códice regresa", "Vuelve a por él cuando estés listo", NotifyKind.Info);
            SpawnBooks();
        }

        // ------------------------------------------------------------------
        // Utilidades

        void SpawnMimic(Vector3 near)
        {
            Vector3 ground = near;
            if (Physics.Raycast(near + Vector3.up * 0.5f, Vector3.down, out var hit, 6f, ~(1 << 2), QueryTriggerInteraction.Ignore))
                ground = hit.point;
            var player = PlayerHealth.Instance;
            Vector3 look = player != null ? player.transform.position - ground : Vector3.forward;
            look.y = 0f;
            var m = Minion.Spawn(Minion.Kind.Mimico, ground, Quaternion.LookRotation(look.sqrMagnitude > 0.01f ? look : Vector3.forward), paperMat);
            mimics.Add(m);
        }

        void RefreshObjective()
        {
            string dots = "";
            for (int i = 0; i < attempts; i++)
                dots += i < attemptsLeft ? "<color=#ffd166>●</color> " : "<color=#555555>●</color> ";

            string body;
            if (tier == BookTier.Sol)
            {
                body = "";
                foreach (var b in good) if (b != null && hints.TryGetValue(b, out var h)) body += $"<i>{h}</i>";
                OasisHUD.Instance.SetObjective("Códice del Sol", body);
                return;
            }

            int filled = Mathf.Clamp(Mathf.RoundToInt(progress / 10f), 0, 10);
            string bar = "<color=#4ade80>" + new string('|', filled * 2) + "</color><color=#555555>" + new string('|', (10 - filled) * 2) + "</color>";
            body = $"<b>{ResearchIdeas.Title(tier)}</b>\nAvance: {bar} {progress}%   ·   Intentos: {dots}\n";
            if (state == State.Fighting)
                body += "\n<color=#ff6b6b>¡Derrota a los guardianes que despertaste!</color>";
            else if (!briefed)
                body += "\nHabla con el <color=#7fe7ff>bibliotecario</color> (en la entrada) para saber en qué sección buscar.";
            else
            {
                int n = 1;
                foreach (var b in good)
                    if (b != null && hints.TryGetValue(b, out var h)) body += $"\n<i>{n++}. {h}</i>";
            }

            OasisHUD.Instance.SetObjective($"Idea perdida · {BookTiers.Name(tier)}", body);
        }

        string Location(Vector3 p)
        {
            Transform e = entrance != null ? entrance : transform;
            Vector3 fwd = Center() - e.position;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.01f) fwd = e.forward;
            fwd.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, fwd);
            Vector3 v = p - e.position;
            float side = Vector3.Dot(v, right);
            float depth = Vector3.Dot(v, fwd);

            float maxDepth = 1f;
            foreach (var b in books) if (b != null) maxDepth = Mathf.Max(maxDepth, Vector3.Dot(b.transform.position - e.position, fwd));

            string where = depth > maxDepth * 0.66f ? "al fondo de la sala" : depth < maxDepth * 0.33f ? "cerca de la entrada" : "a mitad de la sala";
            string lr = Mathf.Abs(side) < 1.2f ? "justo al frente" : side > 0 ? "a tu derecha" : "a tu izquierda";
            return $"{where}, {lr} al entrar";
        }

        Vector3 Center()
        {
            if (spawnPoints != null && spawnPoints.Length > 0)
            {
                Vector3 sum = Vector3.zero;
                int n = 0;
                foreach (var s in spawnPoints) if (s != null) { sum += s.position; n++; }
                if (n > 0) return sum / n;
            }
            return transform.position;
        }

        /// <summary>Sitios por toda la sala: cada fragmento bueno en una sección distinta, los malos repartidos.</summary>
        List<Vector3> SpreadSpots(int distinctFirst, int total)
        {
            Vector3 c = sections.Center;
            var candidates = FindSpots(c, sections.MaxReach, 80);
            if (spawnPoints != null)
                foreach (var sp in spawnPoints) if (sp != null) candidates.Add(sp.position);
            // Solo los que están dentro de esta sala (hay espacio libre entre el centro y el sitio)
            Vector3 eye = c + Vector3.up * 2.4f;
            candidates.RemoveAll(p => Physics.Linecast(eye, new Vector3(p.x, eye.y, p.z), ~(1 << 2), QueryTriggerInteraction.Ignore));
            var spots = sections.Spread(candidates, distinctFirst, total);
            if (spots.Count < total)
                foreach (var p in GetSpots(total - spots.Count))
                    if (!spots.Contains(p)) spots.Add(p);
            return spots;
        }

        List<Vector3> GetSpots(int count)
        {
            var list = new List<Vector3>();
            if (spawnPoints != null)
                foreach (var s in spawnPoints) if (s != null) list.Add(s.position);
            Shuffle(list);
            if (list.Count > count) list.RemoveRange(count, list.Count - count);
            if (list.Count < count)
                foreach (var p in FindSpots(transform.position, autoRadius, count - list.Count, list)) list.Add(p);
            return list;
        }

        /// <summary>
        /// Busca sitios para libros: delante de estanterías y paredes, dentro del radio, separados entre sí.
        /// La usa también la herramienta del editor.
        /// </summary>
        public static List<Vector3> FindSpots(Vector3 center, float radius, int count, List<Vector3> existing = null)
        {
            var candidates = new List<Vector3>();
            int mask = ~(1 << 2);
            float floorY = center.y;
            if (Physics.Raycast(center + Vector3.up * 1.5f, Vector3.down, out var floorHit, 6f, mask, QueryTriggerInteraction.Ignore))
                floorY = floorHit.point.y;
            Vector3 eye = new Vector3(center.x, floorY + 1.3f, center.z);

            // Delante de estanterías
            foreach (var r in FindRenderersByPrefix("Prop_BookCase", "Prop_BookStash", "Prop_TableSet"))
            {
                Vector3 c = r.bounds.center;
                if (Vector3.Distance(new Vector3(c.x, center.y, c.z), center) > radius) continue;
                if (Mathf.Abs(c.y - floorY) > 4f) continue;
                Vector3 toCenter = center - c;
                toCenter.y = 0f;
                Vector3 p = c + toCenter.normalized * (Mathf.Max(r.bounds.extents.x, r.bounds.extents.z) * 0.6f + 0.5f);
                p.y = floorY + 1.3f;
                candidates.Add(p);
            }

            // Delante de paredes (rayos en círculo)
            for (int a = 0; a < 360; a += 12)
            {
                Vector3 dir = Quaternion.Euler(0f, a, 0f) * Vector3.forward;
                if (!Physics.Raycast(eye, dir, out var hit, radius, mask, QueryTriggerInteraction.Ignore)) continue;
                if (hit.distance < 1.8f) continue;
                Vector3 p = hit.point - dir * 0.6f;
                if (!Physics.Raycast(p, Vector3.down, out var down, 2.5f, mask, QueryTriggerInteraction.Ignore)) continue;
                p.y = down.point.y + 1.3f;
                candidates.Add(p);
            }

            // Quitamos los que chocan con algo
            candidates.RemoveAll(p => Physics.CheckSphere(p, 0.25f, mask, QueryTriggerInteraction.Ignore));

            // Elegimos puntos repartidos (el más lejano de los ya elegidos cada vez)
            var chosen = new List<Vector3>();
            var taken = new List<Vector3>();
            if (existing != null) taken.AddRange(existing);
            while (chosen.Count < count && candidates.Count > 0)
            {
                int best = -1;
                float bestD = -1f;
                for (int i = 0; i < candidates.Count; i++)
                {
                    float d = float.MaxValue;
                    foreach (var t in taken) d = Mathf.Min(d, Vector3.Distance(t, candidates[i]));
                    if (taken.Count == 0) d = Random.value;
                    if (d > bestD) { bestD = d; best = i; }
                }
                if (taken.Count > 0 && bestD < 1.4f) break;
                chosen.Add(candidates[best]);
                taken.Add(candidates[best]);
                candidates.RemoveAt(best);
            }
            return chosen;
        }

        static List<Renderer> FindRenderersByPrefix(params string[] prefixes)
        {
            var result = new List<Renderer>();
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            foreach (var root in scene.GetRootGameObjects())
                foreach (var t in root.GetComponentsInChildren<Transform>())
                {
                    bool match = false;
                    foreach (var p in prefixes) if (t.name.StartsWith(p)) { match = true; break; }
                    if (!match) continue;
                    var r = t.GetComponentInChildren<Renderer>();
                    if (r != null) result.Add(r);
                }
            return result;
        }

        static void Shuffle<T>(List<T> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.8f, 0.3f, 0.5f);
            Gizmos.DrawWireSphere(transform.position, autoRadius);
            if (spawnPoints == null) return;
            Gizmos.color = new Color(1f, 0.5f, 0.1f, 0.9f);
            foreach (var s in spawnPoints) if (s != null) Gizmos.DrawWireCube(s.position, new Vector3(0.4f, 0.5f, 0.15f));
        }
    }
}
