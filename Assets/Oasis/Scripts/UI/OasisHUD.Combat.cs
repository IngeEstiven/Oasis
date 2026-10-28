using PrimeTween;
using UnityEngine;
using UnityEngine.UI;

namespace Oasis
{
    /// <summary>
    /// HUD de combate: mira, marcador de golpe, arma actual, habilidades con enfriamiento,
    /// barra de definitiva, pociones e iconos de potenciadores activos.
    /// </summary>
    public partial class OasisHUD
    {
        class Slot
        {
            public RectTransform root;
            public Image bg, cdFill, border;
            public Text key, name, cdText;
            public bool wasReady = true;
        }

        RectTransform combatRoot, weaponTabs, crosshair, hitMarker, potionRoot, buffRoot;
        Text weaponName, potionLabel, potionKey;
        Text[] weaponTabTexts;
        Image[] weaponTabBgs;
        Slot[] slots;
        Image ultFill, ultGlow;
        Image[] potionCells;
        Text[] potionCounts;
        Image[] buffPills;
        Text[] buffTexts;
        float hitMarkerAlpha, ultPulse;
        bool combatBuilt;
        CanvasGroup hitMarkerGroup;
        PlayerCombat lastCombat;

        // ---------------- API ----------------

        public void SetWeapon(PlayerCombat pc)
        {
            if (!combatBuilt || pc == null) return;
            lastCombat = pc;
            var w = pc.Current;
            weaponName.text = w.Name.ToUpperInvariant();
            weaponName.color = Color.Lerp(w.Color, Color.white, 0.25f);
            for (int i = 0; i < weaponTabTexts.Length; i++)
            {
                bool on = i == pc.CurrentIndex;
                if (i < pc.Weapons.Count) weaponTabTexts[i].text = $"{i + 1}  {pc.Weapons[i].Name}";
                weaponTabTexts[i].color = on ? Color.white : new Color(1f, 1f, 1f, 0.45f);
                weaponTabBgs[i].color = on ? new Color(w.Color.r, w.Color.g, w.Color.b, 0.55f) : new Color(0f, 0f, 0f, 0.4f);
            }
            for (int i = 0; i < slots.Length; i++)
            {
                slots[i].name.text = w.AbilityNames[i];
                slots[i].border.color = w.Color;
                slots[i].cdFill.color = new Color(0f, 0f, 0f, 0.7f);
                slots[i].wasReady = true;
            }
            ultFill.color = w.Color;
            Juice.Punch(weaponName.rectTransform, 0.2f, 0.35f);
        }

        public void UpdateAbilities(PlayerCombat pc)
        {
            if (!combatBuilt || pc == null) return;
            if (lastCombat != pc) SetWeapon(pc);
            var w = pc.Current;
            bool pad = pc.Input != null && pc.Input.UsingGamepad;
            slots[0].key.text = pad ? "R1" : "Clic der.";
            slots[1].key.text = pad ? "L2" : "F";
            slots[2].key.text = pad ? "□" : "R";

            // Espada del Razonamiento: contador de 60 s o bloqueada
            int si = PlayerCombat.SwordIndex;
            if (si < weaponTabTexts.Length)
            {
                float left = pc.SwordTimeLeft;
                bool on = si == pc.CurrentIndex;
                if (left > 0f)
                {
                    weaponTabTexts[si].text = $"{si + 1}  Espada  {Mathf.CeilToInt(left)} s";
                    bool warn = left < 10f && Mathf.Repeat(Time.unscaledTime * 3f, 1f) < 0.5f;
                    weaponTabTexts[si].color = warn ? new Color(1f, 0.4f, 0.4f) : (on ? Color.white : new Color(1f, 1f, 1f, 0.6f));
                }
                else
                {
                    weaponTabTexts[si].text = $"{si + 1}  Espada (búscala)";
                    weaponTabTexts[si].color = new Color(1f, 1f, 1f, 0.3f);
                }
            }

            for (int i = 0; i < 2; i++)
            {
                float rem = pc.CooldownRemaining(pc.CurrentIndex, i);
                float k = w.Cooldowns[i] > 0f ? rem / w.Cooldowns[i] : 0f;
                var s = slots[i];
                s.cdFill.fillAmount = k;
                s.cdText.text = rem > 0.05f ? (rem >= 1f ? Mathf.CeilToInt(rem).ToString() : rem.ToString("0.0")) : "";
                bool ready = rem <= 0.05f;
                if (ready && !s.wasReady) Juice.Punch(s.root, 0.25f, 0.3f);
                s.wasReady = ready;
                s.name.color = ready ? Color.white : new Color(1f, 1f, 1f, 0.5f);
            }

            // Definitiva
            float u = pc.UltimateCharge;
            var us = slots[2];
            us.cdFill.fillAmount = 1f - u;
            us.cdText.text = u < 1f ? Mathf.FloorToInt(u * 100f) + "%" : "";
            ultFill.fillAmount = u;
            bool ultReady = u >= 1f;
            if (ultReady && !us.wasReady) { Juice.Punch(us.root, 0.4f, 0.5f); SynthAudio.Play(SynthAudio.Sound.Notify, 0.5f, 1.4f); }
            us.wasReady = ultReady;
            ultPulse += Time.unscaledDeltaTime * 5f;
            var g = w.Color;
            g.a = ultReady ? 0.35f + Mathf.Sin(ultPulse) * 0.25f : 0f;
            ultGlow.color = g;
            us.name.color = ultReady ? Color.white : new Color(1f, 1f, 1f, 0.5f);

            // Pociones
            var inv = PlayerInventory.Instance;
            if (inv != null)
            {
                int total = 0;
                for (int i = 0; i < potionCells.Length; i++)
                {
                    var t = (PotionType)i;
                    int n = inv.PotionCount(t);
                    total += n;
                    var c = PotionInfo.Tint(t);
                    bool sel = inv.SelectedPotion == t;
                    c.a = n > 0 ? (sel ? 1f : 0.55f) : 0.15f;
                    potionCells[i].color = c;
                    potionCells[i].rectTransform.localScale = Vector3.one * (sel ? 1.18f : 1f);
                    potionCounts[i].text = n > 0 ? n.ToString() : "";
                }
                var st = inv.SelectedPotion;
                potionLabel.text = $"{PotionInfo.Name(st)}  <color=#ffffffaa>x{inv.PotionCount(st)}</color>";
                potionKey.text = pad ? "L1 beber  ·  ◀ ▶ elegir" : "Q beber  ·  Tab elegir";
                potionRoot.gameObject.SetActive(total > 0);
            }
        }

        public void HitMarker()
        {
            if (!combatBuilt) return;
            hitMarkerAlpha = 1f;
            hitMarker.localScale = Vector3.one * 1.4f;
        }

        public void SetBuffs(PlayerBuffs b)
        {
            if (!combatBuilt || b == null) return;
            int shown = 0;
            for (int i = 1; i < PotionInfo.All.Length; i++)
            {
                var t = (PotionType)i;
                if (!b.Active(t)) continue;
                if (shown >= buffPills.Length) break;
                var pill = buffPills[shown];
                pill.gameObject.SetActive(true);
                var c = PotionInfo.Tint(t) * 0.6f;
                c.a = 0.85f;
                float rem = b.Remaining(t);
                if (rem < 3f && Mathf.Repeat(Time.time * 4f, 1f) < 0.5f) c.a = 0.4f; // parpadea al acabarse
                pill.color = c;
                buffTexts[shown].text = $"{PotionInfo.Short(t)}  {Mathf.CeilToInt(rem)}s";
                shown++;
            }
            for (int i = shown; i < buffPills.Length; i++) buffPills[i].gameObject.SetActive(false);
        }

        // ---------------- Construcción ----------------

        void BuildCombat(RectTransform root)
        {
            // Mira
            crosshair = new GameObject("Mira", typeof(RectTransform)).GetComponent<RectTransform>();
            crosshair.SetParent(root, false);
            Place(crosshair, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(40, 40));
            var dot = Img("Punto", crosshair, new Color(1f, 1f, 1f, 0.85f));
            Place(dot.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(5, 5));
            for (int i = 0; i < 4; i++)
            {
                var line = Img("Linea", crosshair, new Color(1f, 1f, 1f, 0.55f));
                Vector2 dir = i == 0 ? Vector2.up : i == 1 ? Vector2.down : i == 2 ? Vector2.left : Vector2.right;
                bool vertical = i < 2;
                Place(line.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), dir * 12f, vertical ? new Vector2(2, 8) : new Vector2(8, 2));
            }
            hitMarker = new GameObject("Golpe", typeof(RectTransform)).GetComponent<RectTransform>();
            hitMarker.SetParent(crosshair, false);
            Place(hitMarker, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(40, 40));
            for (int i = 0; i < 4; i++)
            {
                var line = Img("X", hitMarker, new Color(1f, 1f, 1f, 1f));
                float a = 45f + i * 90f;
                Vector2 d = Quaternion.Euler(0f, 0f, a) * Vector2.up;
                Place(line.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), d * 13f, new Vector2(3, 10));
                line.rectTransform.localRotation = Quaternion.Euler(0f, 0f, a);
            }
            hitMarker.gameObject.AddComponent<CanvasGroup>().alpha = 0f;

            // Panel de combate (abajo al centro)
            combatRoot = new GameObject("Combate", typeof(RectTransform)).GetComponent<RectTransform>();
            combatRoot.SetParent(root, false);
            Place(combatRoot, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 30), new Vector2(640, 230));

            weaponName = Txt("Arma", combatRoot, "", 30, TextAnchor.MiddleCenter);
            Place(weaponName.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -36), new Vector2(640, 40));

            weaponTabs = new GameObject("Armas", typeof(RectTransform)).GetComponent<RectTransform>();
            weaponTabs.SetParent(combatRoot, false);
            Place(weaponTabs, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(640, 30));
            weaponTabTexts = new Text[3];
            weaponTabBgs = new Image[3];
            for (int i = 0; i < 3; i++)
            {
                var bg = Img("Pestaña", weaponTabs, new Color(0f, 0f, 0f, 0.4f));
                Place(bg.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2((i - 1) * 212f, 0f), new Vector2(204, 28));
                weaponTabBgs[i] = bg;
                var t = Txt("Nombre", bg.rectTransform, "", 17, TextAnchor.MiddleCenter);
                Stretch(t.rectTransform);
                weaponTabTexts[i] = t;
            }

            slots = new Slot[3];
            for (int i = 0; i < 3; i++)
            {
                bool ult = i == 2;
                float size = ult ? 110f : 92f;
                float x = ult ? 150f : (i == 0 ? -150f : 0f);
                var s = new Slot();
                s.border = Img("Habilidad", combatRoot, Color.white);
                s.root = s.border.rectTransform;
                Place(s.root, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(x, 40), new Vector2(size, size));
                s.bg = Img("Fondo", s.root, new Color(0.06f, 0.06f, 0.1f, 0.92f));
                Place(s.bg.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size - 6, size - 6));
                s.cdFill = Img("Enfriamiento", s.root, new Color(0f, 0f, 0f, 0.7f));
                Place(s.cdFill.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size - 6, size - 6));
                s.cdFill.type = Image.Type.Filled;
                s.cdFill.fillMethod = Image.FillMethod.Radial360;
                s.cdFill.fillOrigin = (int)Image.Origin360.Top;
                s.cdFill.fillClockwise = false;
                s.cdFill.fillAmount = 0f;
                s.name = Txt("Nombre", s.root, "", ult ? 17 : 15, TextAnchor.MiddleCenter);
                s.name.horizontalOverflow = HorizontalWrapMode.Wrap;
                Place(s.name.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 6), new Vector2(size - 12, size - 30));
                s.cdText = Txt("Tiempo", s.root, "", ult ? 30 : 34, TextAnchor.MiddleCenter);
                s.cdText.color = new Color(1f, 0.9f, 0.6f);
                Stretch(s.cdText.rectTransform);
                var keyBg = Img("Tecla", s.root, new Color(0f, 0f, 0f, 0.85f));
                Place(keyBg.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0, 0), new Vector2(84, 24));
                s.key = Txt("Texto", keyBg.rectTransform, "", 16, TextAnchor.MiddleCenter);
                Stretch(s.key.rectTransform);
                slots[i] = s;
            }

            // Barra de definitiva bajo los slots
            var ubg = Img("Definitiva", combatRoot, new Color(0f, 0f, 0f, 0.6f));
            Place(ubg.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 8), new Vector2(420, 10));
            ultFill = Img("Carga", ubg.rectTransform, Color.white);
            Stretch(ultFill.rectTransform);
            ultFill.type = Image.Type.Filled;
            ultFill.fillMethod = Image.FillMethod.Horizontal;
            ultFill.fillAmount = 0f;
            ultGlow = Img("Brillo", slots[2].root, new Color(1f, 1f, 1f, 0f));
            Place(ultGlow.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(132, 132));
            ultGlow.transform.SetAsFirstSibling();
            ultGlow.raycastTarget = false;

            // Pociones (encima de la vida, abajo a la izquierda)
            potionRoot = Img("Pociones", root, new Color(0f, 0f, 0f, 0.5f)).rectTransform;
            Place(potionRoot, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(40, 104), new Vector2(440, 76));
            potionCells = new Image[PotionInfo.All.Length];
            potionCounts = new Text[PotionInfo.All.Length];
            for (int i = 0; i < potionCells.Length; i++)
            {
                var cell = Img("Pocion", potionRoot, Color.white);
                Place(cell.rectTransform, new Vector2(0f, 0f), new Vector2(0.5f, 0.5f), new Vector2(30 + i * 42, 24), new Vector2(30, 30));
                potionCells[i] = cell;
                var n = Txt("N", cell.rectTransform, "", 18, TextAnchor.MiddleCenter);
                n.color = Color.black;
                Stretch(n.rectTransform);
                potionCounts[i] = n;
            }
            potionLabel = Txt("Nombre", potionRoot, "", 20, TextAnchor.MiddleLeft);
            Place(potionLabel.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(12, -2), new Vector2(420, 28));
            potionKey = Txt("Tecla", potionRoot, "", 15, TextAnchor.MiddleRight);
            potionKey.color = new Color(1f, 1f, 1f, 0.65f);
            Place(potionKey.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-10, 10), new Vector2(200, 26));
            potionRoot.gameObject.SetActive(false);

            // Potenciadores activos (encima de las pociones)
            buffRoot = new GameObject("Potenciadores", typeof(RectTransform)).GetComponent<RectTransform>();
            buffRoot.SetParent(root, false);
            Place(buffRoot, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(40, 190), new Vector2(440, 32));
            buffPills = new Image[4];
            buffTexts = new Text[4];
            for (int i = 0; i < 4; i++)
            {
                var p = Img("Efecto", buffRoot, Color.white);
                Place(p.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(i * 108, 0), new Vector2(102, 30));
                var t = Txt("Texto", p.rectTransform, "", 16, TextAnchor.MiddleCenter);
                Stretch(t.rectTransform);
                buffPills[i] = p;
                buffTexts[i] = t;
                p.gameObject.SetActive(false);
            }

            combatBuilt = true;
        }

        void UpdateCombat(float dt)
        {
            if (!combatBuilt) return;
            hitMarkerAlpha = Mathf.MoveTowards(hitMarkerAlpha, 0f, dt * 5f);
            if (hitMarkerGroup == null) hitMarkerGroup = hitMarker.GetComponent<CanvasGroup>();
            hitMarkerGroup.alpha = hitMarkerAlpha;
            hitMarker.localScale = Vector3.Lerp(hitMarker.localScale, Vector3.one, 1f - Mathf.Exp(-18f * dt));
            bool showCombat = lastCombat != null;
            combatRoot.gameObject.SetActive(showCombat);
            crosshair.gameObject.SetActive(showCombat && pauseGroup.alpha < 0.5f && !GameTime.Modal);
        }
    }
}
