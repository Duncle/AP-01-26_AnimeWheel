using System;
using System.Collections.Generic;
using System.Linq;
using AnimeWheel.Domain;
using UnityEngine;
using UnityEngine.UIElements;

namespace AnimeWheel.Presentation
{
    [Serializable]
    internal sealed class AppTheme
    {
        public string id;
        public string title;
        public string[] colors;
    }

    internal sealed class AppThemes
    {
        public enum Role
        {
            Background, Surface, Panel, Raised, Border, Text, Muted, Accent, OnAccent,
            Gold, Error, Wheel1
        }

        public static readonly string[] Labels = new[]
        {
            "Фон приложения", "Навигация", "Панели и поля", "Карточки и выделение", "Границы",
            "Основной текст", "Вторичный текст", "Основной акцент", "Текст на акценте",
            "Золотой акцент", "Ошибки"
        }.Concat(Enumerable.Range(1, SectorColors.Count).Select(n => $"Сектор {n}")).ToArray();

        private const string BuiltInId = "purple";
        private const string StorageKey = "AnimeWheel.Appearance.v1";
        private readonly AppTheme builtIn = new()
        {
            id = BuiltInId,
            title = "Фиолетовая",
            colors = new[]
            {
                "#21112E", "#2B1839", "#301D3F", "#412B4D", "#795482",
                "#FBF2FF", "#D9C6E1", "#C485F5", "#180B22", "#FFDC72", "#FF8192",
                "#FECE11", "#FD8E1E", "#FC2CAB", "#932AF9", "#2960FC", "#01C0AE", "#FEBB0F", "#FEAC0F",
                "#FC762C", "#FB603E", "#FB374D", "#FB2B5D", "#E426CD", "#D824D5", "#CA25EC", "#AE29F8",
                "#7730FB", "#5737FC", "#1893FD", "#0FAFFD", "#07CDFE", "#02E3FE", "#01ECEE", "#01D3C2",
                "#02B98E", "#03BE62", "#1DC83C", "#4BCF2A", "#88E120", "#CDEF0B", "#F3F109", "#FEE70B"
            }
        };

        [Serializable]
        private sealed class SavedThemes
        {
            public string active = BuiltInId;
            public List<AppTheme> custom = new();
        }

        private readonly SavedThemes saved;
        private readonly Color[] palette = new Color[Labels.Length];
        private readonly Dictionary<(Color, bool), Texture2D> gradients = new();

        private readonly List<AppTheme> presets = new();

        public AppThemes()
        {
            presets.Add(builtIn);
            Add("coral", "Ночное небо и коралл", "071932 0C233F 102C49 1E4160 7099BC F4FBFF C1D5E9 FF9689 24151B 61D7FF FF828D");
            Add("emerald", "Изумруд и янтарь", "002419 063323 09412E 16563E 689F88 F5FFF8 B7DECD 83F8BF 05241A FFD247 FF938B");
            Add("berry", "Черника и бирюза", "100D40 181650 201D63 343278 8383CB FAF8FF C8C6F0 80B7FF 101332 68F5E9 FF909F");
            Add("graphite", "Графит и малина", "201D22 29262A 343035 494248 977785 FFF8FA DBCDD3 F95D90 240B15 FFC38E FF8991");
            Add("mint", "Шоколад и мята", "29130E 391C12 482418 623727 B57F65 FFF7EF E9C8B6 B5FFD2 122416 FFBF60 FF9788");

            void Add(string id, string title, string colors) => presets.Add(new AppTheme
            {
                id = id, title = title,
                colors = colors.Split(' ').Select(hex => "#" + hex)
                    .Concat(builtIn.colors.Skip((int)Role.Wheel1)).ToArray()
            });

            if (PlayerPrefs.HasKey(StorageKey))
            {
                try
                {
                    saved = JsonUtility.FromJson<SavedThemes>(PlayerPrefs.GetString(StorageKey));
                }
                catch (ArgumentException)
                {
                    // A broken preference file can be replaced by the built-in theme.
                }
            }

            saved ??= new SavedThemes();
            saved.custom ??= new List<AppTheme>();
            saved.custom.RemoveAll(theme => theme == null || string.IsNullOrEmpty(theme.id) || presets.Exists(p => p.id == theme.id));
            foreach (AppTheme theme in saved.custom)
            {
                if (theme.colors?.Length == Labels.Length)
                    continue;
                var migrated = (string[])builtIn.colors.Clone();
                if (theme.colors != null)
                    Array.Copy(theme.colors, migrated, Math.Min(migrated.Length, theme.colors.Length));
                theme.colors = migrated;
            }
            ResolvePalette();
            CacheLoadingTheme();
        }

        public AppTheme Current => presets.Find(theme => theme.id == saved.active) ?? saved.custom.Find(theme => theme.id == saved.active) ?? builtIn;
        public bool IsBuiltIn => presets.Contains(Current);
        public Color this[Role role] => palette[(int)role];

        public IEnumerable<AppTheme> All
        {
            get
            {
                foreach (AppTheme preset in presets)
                    yield return preset;
                foreach (AppTheme theme in saved.custom)
                    yield return theme;
            }
        }

        public void Select(string id)
        {
            saved.active = id;
            ResolvePalette();
            Save();
        }

        public void CreateCopy()
        {
            AppTheme source = Current;
            int suffix = 1;
            string title;
            do
            {
                title = $"{source.title} · {suffix++}";
            } while (saved.custom.Exists(theme => theme.title == title));

            var copy = new AppTheme
            {
                id = Guid.NewGuid().ToString("N"),
                title = title,
                colors = (string[])source.colors.Clone()
            };
            saved.custom.Add(copy);
            Select(copy.id);
        }

        public bool Rename(string title)
        {
            if (IsBuiltIn || string.IsNullOrWhiteSpace(title))
                return false;
            title = title.Trim();
            if (presets.Exists(p => p.title == title) || saved.custom.Exists(theme => theme != Current && theme.title == title))
                return false;
            Current.title = title;
            Save();
            return true;
        }

        public void DeleteCurrent()
        {
            if (IsBuiltIn)
                return;
            saved.custom.Remove(Current);
            Select(BuiltInId);
        }

        public bool SetColor(int index, string input)
        {
            if (IsBuiltIn || !TryReadColor(input, out Color color))
                return false;
            Current.colors[index] = "#" + ColorUtility.ToHtmlStringRGB(color);
            palette[index] = color;
            Save();
            return true;
        }

        public int[] SectorPalette()
        {
            var result = new int[SectorColors.Count];
            for (int i = 0; i < result.Length; i++)
            {
                Color32 c = palette[(int)Role.Wheel1 + i];
                result[i] = c.r << 16 | c.g << 8 | c.b;
            }
            return result;
        }

        public Color ParticipantColor(WheelSession session, int index)
        {
            // Sessions saved before the palette upgrade have no colour snapshot.
            if (session.SectorRgb == null || session.SectorRgb.Length != session.Candidates.Count)
                session.SectorRgb = SectorColors.Assign(session, SectorPalette());
            int rgb = session.SectorRgb[index];
            return new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
        }

        public string ColorHex(int index) => "#" + ColorUtility.ToHtmlStringRGB(palette[index]);

        public void Apply(VisualElement element)
        {
            Color ink = this[Role.Text];
            if (element.parent != null && element.parent.style.color.keyword == StyleKeyword.Undefined)
                ink = element.parent.style.color.value;
            Apply(element, ink);
        }

        private void Apply(VisualElement element, Color ink)
        {
            if (element.ClassListContains("app"))
            {
                ink = this[Role.Text];
                element.style.backgroundColor = this[Role.Background];
            }

            if (element.ClassListContains("frame"))
            {
                element.style.backgroundColor = this[Role.Background];
                element.style.backgroundImage = Gradient(this[Role.Background], false);
            }

            if (element.ClassListContains("surface"))
                element.style.backgroundColor = this[Role.Surface];
            if (element.ClassListContains("panel"))
                element.style.backgroundColor = this[Role.Panel];
            if (element.ClassListContains("raised"))
                element.style.backgroundColor = this[Role.Raised];
            if (element.ClassListContains("card"))
                element.style.backgroundImage = Gradient(element.style.backgroundColor.value, false);
            if (element.ClassListContains("edge"))
                SetBorder(element, this[Role.Border]);
            if (element.ClassListContains("frame"))
                SetBorder(element, Color.Lerp(this[Role.Border], this[Role.Accent], 0.52f));
            if (element.ClassListContains("muted"))
                ink = this[Role.Muted];
            if (element.ClassListContains("gold-text"))
                ink = this[Role.Gold];
            if (element.ClassListContains("gold-edge"))
                SetBorder(element, this[Role.Gold]);
            if (element.ClassListContains("error-text"))
                ink = this[Role.Error];
            if (element.ClassListContains("error-edge"))
                SetBorder(element, this[Role.Error]);
            if (element.ClassListContains("accent-fill"))
            {
                element.style.backgroundColor = Color.clear;
                element.style.backgroundImage = Gradient(this[Role.Accent], true);
                ink = this[Role.OnAccent];
                SetBorder(element, this[Role.Accent]);
            }

            if (element.ClassListContains("check-fill"))
            {
                element.style.backgroundColor = this[Role.Accent];
                ink = this[Role.OnAccent];
            }

            if (element.ClassListContains("battle-status"))
            {
                element.style.backgroundColor = this[Role.Gold];
                ink = this[Role.OnAccent];
            }
            if (element.ClassListContains("selected-match"))
                SetBorder(element, this[Role.Accent]);
            element.style.color = ink;
            if (element.ClassListContains("switch-knob"))
                element.style.backgroundColor = this[element.ClassListContains("on") ? Role.OnAccent : Role.Text];
            // USS supplies the default. Runtime palettes need the per-field override in Unity 6.
#pragma warning disable CS0618
            if (element is TextField field)
            {
                field.textSelection.cursorColor = this[Role.Gold];
                var highlight = this[Role.Accent];
                highlight.a = .38f;
                field.textSelection.selectionColor = highlight;
            }
#pragma warning restore CS0618
            if (element is ThemeIcon or BracketGraphic)
                element.MarkDirtyRepaint();

            if (element.ClassListContains("unity-base-text-field__input") ||
                element.ClassListContains("unity-toggle__checkmark"))
            {
                element.style.backgroundColor = this[Role.Panel];
                SetBorder(element, this[Role.Border]);
            }
            if (element.ClassListContains("unity-base-slider__tracker"))
                element.style.backgroundColor = this[Role.Border];
            if (element.ClassListContains("unity-base-slider__dragger"))
            {
                element.style.backgroundColor = this[Role.Accent];
                SetBorder(element, this[Role.Text]);
            }
            if (element.ClassListContains("unity-toggle__checkmark"))
                element.style.unityBackgroundImageTintColor = this[Role.Gold];
            if (element.ClassListContains("active") && element.ClassListContains("tab"))
                SetBorder(element, this[Role.Gold]);

            foreach (VisualElement child in element.hierarchy.Children())
                Apply(child, ink);
            if (element is WheelGraphic wheel)
                wheel.RefreshColors();
        }

        public static void SetBorder(VisualElement element, Color color)
        {
            element.style.borderTopColor = color;
            element.style.borderRightColor = color;
            element.style.borderBottomColor = color;
            element.style.borderLeftColor = color;
        }

        public void Dispose()
        {
            foreach (Texture2D texture in gradients.Values)
                UnityEngine.Object.Destroy(texture);
            gradients.Clear();
        }

        private Texture2D Gradient(Color color, bool accent)
        {
            var key = (color, accent);
            if (gradients.TryGetValue(key, out Texture2D existing))
                return existing;

            const int height = 32;
            var texture = new Texture2D(1, height, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave
            };
            Color bottom = Color.Lerp(color, Color.black, accent ? 0.09f : 0.03f);
            Color top = Color.Lerp(color, Color.white, accent ? 0.16f : 0.042f);
            var pixels = new Color[height];
            for (int i = 0; i < height; i++)
                pixels[i] = Color.Lerp(bottom, top, i / (height - 1f));
            texture.SetPixels(pixels);
            texture.Apply(false, true);
            gradients.Add(key, texture);
            return texture;
        }

        private void ResolvePalette()
        {
            for (int i = 0; i < palette.Length; i++)
            {
                if (!TryReadColor(Current.colors[i], out palette[i]))
                    ColorUtility.TryParseHtmlString(builtIn.colors[i], out palette[i]);
            }
        }

        private static bool TryReadColor(string input, out Color color)
        {
            string hex = input?.Trim() ?? string.Empty;
            if (hex.Length == 6 && hex[0] != '#')
                hex = "#" + hex;
            color = default;
            return hex.Length == 7 && hex[0] == '#' && ColorUtility.TryParseHtmlString(hex, out color);
        }

#if UNITY_WEBGL && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")]
        private static extern void AnimeWheelSetLoadingTheme(string colors);
#endif

        private void CacheLoadingTheme()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            const int sectorCount = 16;
            var colors = new List<string>
            {
                ColorHex((int)Role.Background), ColorHex((int)Role.Text),
                ColorHex((int)Role.Gold), ColorHex((int)Role.Accent)
            };
            for (int i = 0; i < sectorCount; i++)
                colors.Add("#" + ColorUtility.ToHtmlStringRGB(WheelGraphic.SectorColor(this, i, sectorCount)));
            AnimeWheelSetLoadingTheme(string.Join(",", colors));
#endif
        }

        private void Save()
        {
            PlayerPrefs.SetString(StorageKey, JsonUtility.ToJson(saved));
            PlayerPrefs.Save();
            CacheLoadingTheme();
        }
    }
}
