using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Threading.Tasks;
using AnimeWheel.Infrastructure;
using AnimeWheel.Domain;
using UnityEngine;
using UnityEngine.UIElements;

namespace AnimeWheel.Presentation
{
    internal sealed partial class AnimeWheelUi
    {
        private MusicLibrary music;
        private IVisualElementScheduledItem musicTick;
        private IVisualElementScheduledItem saveMusicSettings;
        private Slider seekControl;
        private Label musicPosition;
        private bool musicLoading;
        private bool musicImporting;
        private string musicMessage;
        private double trackStarted;

        private readonly struct Match
        {
            public readonly int Id;
            public readonly int Round;
            public readonly float Top;
            public readonly string Status;
            public readonly string[] Entries;

            public Match(int id, int round, float top, string status, string[] entries)
            {
                Id = id;
                Round = round;
                Top = top;
                Status = status;
                Entries = entries;
            }
        }
        private static readonly string[] RoundNames = { "Квалификация", "Четвертьфинал", "Полуфинал", "Финал" };
        private static readonly Match[] Matches =
        {
            new(17, 0, 62, "Завершён", new[] { "Атака титанов", "Бездомный бог", "Дороро", "Вайолет Эвергарден" }),
            new(18, 0, 231, "Текущий", new[] { "Коносуба", "Реинкарнация безработного", "Магическая битва", "Человек-бензопила" }),
            new(19, 0, 400, "Не начался", new[] { "Токийский гуль", "Психопаспорт", "Паразит", "Эльфийская песнь" }),
            new(25, 1, 142, "Не начался", new[] { "Вайолет Эвергарден", "Победитель матча 18" }),
            new(26, 1, 365, "Не начался", new[] { "Победитель матча 19", "Стальной алхимик" }),
            new(29, 2, 256, "Не начался", new[] { "Победитель матча 25", "Победитель матча 26" }),
            new(30, 3, 300, "Не начался", new[] { "Победитель матча 29", "Победитель матча 28" })
        };
        private int roundIndex;
        private int selectedMatch = 18;
        private float bracketZoom = 1f;
        private string bracketSearch = "";
        private string bracketSessionId;

        private void BuildPlayer()
        {
            bool hidden = currentScreen == Screen.Music || (compact &&
                currentScreen is Screen.Session or Screen.Catalog or Screen.History or Screen.Bracket or Screen.Appearance);
            player.EnableInClassList("hidden", hidden);
            player.Clear();
            if (hidden)
                return;

            var title = Row("player-track");
            title.Add(new ThemeIcon(themes, "music"));
            string name = music.Current?.Title ?? "Плейлист пуст";
            Button open = Button("", () => Navigate(Screen.Music), "flat", description: "Открыть музыку");
            open.RemoveFromClassList("icon-only");
            open.AddToClassList("player-track-button");
            open.Add(Text(name, "player-track-name", "strong"));
            title.Add(open);
            player.Add(title);
            player.Add(PlayerControls());
            player.Add(VolumeControl(true));
        }

        private bool HasTrack => music.Current != null;

        private VisualElement PlayerControls()
        {
            var controls = Row("player-controls");
            Button previous = Button("", () => ChangeTrack(-1), "flat", "previous", "Предыдущий трек");
            Button toggle = Button("", TogglePlayback, "primary", music.Playing ? "pause" : "play",
                music.Playing ? "Пауза" : "Воспроизвести");
            toggle.AddToClassList("player-toggle");
            Button next = Button("", () => ChangeTrack(1), "flat", "next", "Следующий трек");
            previous.SetEnabled(HasTrack);
            toggle.SetEnabled(HasTrack && !musicLoading);
            next.SetEnabled(HasTrack);
            controls.Add(previous);
            controls.Add(toggle);
            controls.Add(next);
            return controls;
        }

        private VisualElement VolumeControl(bool showNumber)
        {
            var control = Row("player-volume");
            control.Add(new ThemeIcon(themes, "volume"));
            var slider = new Slider(0, 100) { value = volume, tooltip = "Громкость" };
            slider.AddToClassList("slider");
            control.Add(slider);
            volumeControls.Add(slider);
            if (showNumber)
            {
                Label label = Text($"{volume:0}%", "volume-label");
                volumeLabels.Add(label);
                control.Add(label);
            }
            slider.RegisterValueChangedCallback(evt =>
            {
                volume = evt.newValue;
                music.SetVolume(volume);
                SaveMusicSettings();
                foreach (Slider item in volumeControls)
                    item.SetValueWithoutNotify(volume);
                foreach (Label item in volumeLabels)
                    item.text = item.ClassListContains("volume-label") ? $"{volume:0}%" : $"Громкость {volume:0} %";
            });
            return control;
        }

        private void InitializeMusic()
        {
            music = new MusicLibrary();
            volume = music.Volume;
            musicTick = app.schedule.Execute(UpdatePlayback).Every(200);
        }

        private void ReleaseMusic()
        {
            musicTick?.Pause();
            saveMusicSettings?.Pause();
            music?.Dispose();
        }

        private void SaveMusicSettings()
        {
            saveMusicSettings?.Pause();
            saveMusicSettings = app.schedule.Execute(music.Save).StartingIn(250);
        }

        private void UpdatePlayback()
        {
            if (music.Current == null || musicLoading)
                return;
            if (music.ContinueAfterEnd && !music.Playing && Time.realtimeSinceStartupAsDouble - trackStarted > 0.3)
            {
                if (music.Tracks.Count > 1)
                    ChangeTrack(1);
                else
                {
                    music.Pause();
                    music.Seek(0);
                    music.Save();
                    RenderPage();
                }
            }

            if (currentScreen == Screen.Music && seekControl != null && musicPosition != null)
            {
                seekControl.SetValueWithoutNotify(music.Position);
                musicPosition.text = $"{Clock((int)music.Position)} / {Clock((int)music.Current.Duration)}";
            }
        }

        private void TogglePlayback()
        {
            if (!HasTrack || musicLoading)
                return;
            if (music.Playing)
            {
                music.Pause();
                RenderPage();
            }
            else
                _ = PlayTrack(music.Current, false);
        }

        private void ChangeTrack(int offset)
        {
            if (!HasTrack || musicLoading)
                return;
            int current = music.Tracks.ToList().IndexOf(music.Current);
            int next = (current + offset + music.Tracks.Count) % music.Tracks.Count;
            _ = PlayTrack(music.Tracks[next], true);
        }

        private async Task PlayTrack(MusicTrack track, bool fromBeginning)
        {
            if (musicLoading || disposed)
                return;
            musicLoading = true;
            musicMessage = null;
            try
            {
                trackStarted = Time.realtimeSinceStartupAsDouble;
                await music.Play(track, fromBeginning, lifetime.Token);
                trackStarted = Time.realtimeSinceStartupAsDouble;
            }
            catch (Exception exception) when (exception is IOException or ArgumentException or UnauthorizedAccessException)
            {
                musicMessage = $"{track.Title} · {exception.Message}";
            }
            catch (OperationCanceledException) { }
            finally
            {
                musicLoading = false;
                if (!disposed)
                    RenderPage();
            }
        }

        private void OpenMusicImport()
        {
            VisualElement dialog = Dialog("Добавить треки");
            TextField paths = Field("", true);
            paths.textEdition.placeholder = "Путь к файлу на каждой строке";
            dialog.Add(paths);
            Label status = Text("", "notice", "edge", "hidden");
            dialog.Add(status);
#if UNITY_EDITOR
            dialog.Add(Actions(Button("Выбрать файл", () =>
            {
                string path = UnityEditor.EditorUtility.OpenFilePanelWithFilters("Выбрать аудиофайл", "",
                    new[] { "Аудио", "mp3,wav,ogg" });
                if (!string.IsNullOrEmpty(path))
                    paths.value = string.IsNullOrEmpty(paths.value) ? path : paths.value.TrimEnd() + "\n" + path;
            }, "gold", "upload"), Button("Выбрать папку", () =>
            {
                string path = UnityEditor.EditorUtility.OpenFolderPanel("Папка с аудио", "", "");
                if (string.IsNullOrEmpty(path))
                    return;
                try
                {
                    string[] formats = { ".mp3", ".wav", ".ogg" };
                    paths.value = string.Join("\n", Directory.EnumerateFiles(path).Where(file =>
                        formats.Contains(Path.GetExtension(file).ToLowerInvariant())).OrderBy(file => file));
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                    status.text = exception.Message;
                    status.RemoveFromClassList("hidden");
                }
            }, "", "catalog")));
#endif
            dialog.Add(Button("Добавить в плейлист", () =>
            {
                string[] files = paths.value.Split('\n').Select(path => path.Trim().Trim('"'))
                    .Where(path => path.Length > 0).Distinct().ToArray();
                _ = ImportMusic(files, status);
            }, "primary"));
            themes.Apply(dialog);
        }

        private async Task ImportMusic(string[] files, Label status)
        {
            if (musicImporting || disposed)
                return;
            var cancellation = lifetime.Token;
            status.RemoveFromClassList("hidden");
            if (files.Length == 0)
            {
                status.text = "Выберите аудиофайлы.";
                return;
            }
            musicImporting = true;
            int added = 0;
            var failures = new List<string>();
            try
            {
                status.text = "Добавляем треки…";
                foreach (string file in files)
                {
                    try
                    {
                        await music.Import(file, cancellation);
                        added++;
                    }
                    catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
                    {
                        failures.Add($"{Path.GetFileName(file)} · {exception.Message}");
                    }
                }
                status.text = $"Добавлено {added} из {files.Length}" + (failures.Count == 0 ? "" : "\n" + string.Join("\n", failures));
                musicMessage = failures.Count == 0 ? null : status.text;
                if (!disposed)
                    RenderPage();
            }
            catch (OperationCanceledException) { }
            finally
            {
                musicImporting = false;
            }
        }

        private void BuildMusic(VisualElement content)
        {
            var back = Button("Вернуться к колесу", () => Navigate(Screen.Wheel), "gold", "arrow-left");
            back.AddToClassList("only-mobile");
            content.Add(back);
            Button add = Button("Добавить треки", OpenMusicImport, "primary", "add");
            add.AddToClassList("prominent");
            Header(content, "Моя музыка", add).AddToClassList("only-desktop");
            var layout = Element("split");
            var list = Card("music-list");
            VisualElement header = TableRow("Трек", "Длительность");
            header.AddToClassList("table-head");
            header.AddToClassList("raised");
            list.Add(header);
            foreach (MusicTrack track in music.Tracks)
            {
                bool current = music.Current == track;
                Button trackButton = Button(track.Title, () => _ = PlayTrack(track, true), "flat", current ? "music" : "play");
                trackButton.AddToClassList("grow");
                trackButton.AddToClassList("music-track-button");
                if (current)
                    trackButton.AddToClassList("gold-text");
                var trackRow = Row("table-row", "edge", "music-track");
                if (current)
                    trackRow.AddToClassList("raised");
                trackRow.Add(trackButton);
                trackRow.Add(Text(Clock((int)track.Duration), "music-length"));
                trackRow.Add(Button("", () =>
                {
                    try
                    {
                        bool playing = current && music.Playing;
                        music.Remove(track);
                        if (playing && HasTrack)
                            _ = PlayTrack(music.Current, true);
                        else
                            RenderPage();
                    }
                    catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                    {
                        Notify("Ошибка удаления", exception.Message);
                    }
                }, "flat", "trash", "Удалить трек"));
                list.Add(trackRow);
            }
            if (!HasTrack)
                list.Add(Text("Плейлист пуст.", "notice", "muted"));
            if (musicMessage != null)
                list.Add(Text(musicMessage, "notice", "error-text"));

            var playerCard = Card("music-now");
            playerCard.Add(Text("Сейчас играет", "section-title", "only-desktop"));
            MusicTrack selected = music.Current;
            playerCard.Add(Text(selected?.Title ?? "Выберите трек", "heading", "center-text"));
            seekControl = null;
            musicPosition = null;
            if (selected != null)
            {
                musicPosition = Text($"{Clock((int)music.Position)} / {Clock((int)selected.Duration)}", "center-text");
                playerCard.Add(musicPosition);
                seekControl = new Slider(0, Mathf.Max(0.01f, selected.Duration)) { value = music.Position, tooltip = "Позиция трека" };
                seekControl.AddToClassList("slider");
                seekControl.RegisterValueChangedCallback(evt =>
                {
                    music.Seek(evt.newValue);
                    SaveMusicSettings();
                    musicPosition.text = $"{Clock((int)music.Position)} / {Clock((int)selected.Duration)}";
                });
                playerCard.Add(seekControl);
            }
            playerCard.Add(PlayerControls());
            Label volumeText = Text($"Громкость {volume:0} %", "strong");
            volumeLabels.Add(volumeText);
            playerCard.Add(volumeText);
            var control = VolumeControl(false);
            control.AddToClassList("fill-width");
            playerCard.Add(control);
            if (compact)
            {
                layout.Add(playerCard);
                layout.Add(list);
            }
            else
            {
                layout.Add(list);
                layout.Add(playerCard);
            }
            content.Add(layout);
            Button addCompact = Button("Добавить треки", OpenMusicImport, "primary", "add");
            addCompact.AddToClassList("only-mobile");
            content.Add(Actions(addCompact));
        }

        private static string Clock(int seconds) => $"{seconds / 60}:{seconds % 60:00}";

        private void BuildBracket(VisualElement content)
        {
            WheelSession session = database.Data.Sessions.Find(item => item.Id == bracketSessionId);
            if (session != null)
            {
                BuildStoredBracket(content, session);
                return;
            }
            content.AddToClassList("bracket-page");
            Header(content, compact ? "Сетка" : "Турнирная сетка", Button(
                bracketOrigin == Screen.History ? "К истории" : "К колесу",
                () => Navigate(bracketOrigin), "primary", "arrow-left"));

            var layout = Element("bracket-layout");
            VisualElement canvas = compact
                ? Element("bracket-compact")
                : new ScrollView(ScrollViewMode.VerticalAndHorizontal);
            if (!compact)
            {
                canvas.AddToClassList("bracket-scroll");
                canvas.AddToClassList("edge");
            }
            layout.Add(canvas);
            var detail = Card("bracket-detail");
            layout.Add(detail);

            var toolbar = Element("toolbar");
            toolbar.Add(Search("Найти тайтл", bracketSearch, value =>
            {
                bracketSearch = value;
                UpdateMatches();
            }));
            var current = Button("К текущему матчу", () =>
            {
                selectedMatch = 18;
                roundIndex = 0;
                bracketSearch = "";
                RenderPage();
                ScrollToMatch();
            }, "primary");
            if (!compact)
                toolbar.Add(current);
            foreach (float change in new[] { -0.15f, 0.15f })
            {
                if (!compact)
                    toolbar.Add(Button(change < 0 ? "−" : "+", () =>
                    {
                        bracketZoom = Mathf.Clamp(bracketZoom + change, 0.7f, 1.6f);
                        UpdateMatches();
                    }));
            }
            content.Add(toolbar);
            var rounds = new ScrollView(ScrollViewMode.Horizontal)
            {
                horizontalScrollerVisibility = ScrollerVisibility.Auto,
                verticalScrollerVisibility = ScrollerVisibility.Hidden
            };
            rounds.AddToClassList("bracket-name-scroll");
            if (compact)
            {
                var buttons = Row("bracket-tabs");
                for (int i = 0; i < RoundNames.Length; i++)
                {
                    int index = i;
                    buttons.Add(Button(RoundNames[i], () =>
                    {
                        roundIndex = index;
                        RenderPage();
                    }, roundIndex == index ? "gold" : "small"));
                }
                rounds.Add(buttons);
                content.Add(rounds);
                content.Add(current);
            }

            content.Add(layout);
            UpdateMatches();

            void UpdateMatches()
            {
                canvas.Clear();
                Match match = Array.Find(Matches, item => item.Id == selectedMatch);
                RenderMatchDetail(detail, match);
                if (compact)
                {
                    foreach (Match candidate in Matches)
                    {
                        if ((bracketSearch.Length != 0 || candidate.Round == roundIndex) && MatchPasses(candidate))
                            canvas.Add(CreateMatchCard(candidate));
                    }
                    if (canvas.childCount == 0)
                        canvas.Add(Text("Матчи не найдены.", "notice", "muted"));
                }
                else
                {
                    canvas.Add(CreateBracketGraphic());
                }
                themes.Apply(layout);
            }
        }

        private bool MatchPasses(Match match)
        {
            if (bracketSearch.Length == 0)
                return true;
            return Array.Exists(match.Entries, entry => entry.Contains(bracketSearch, StringComparison.OrdinalIgnoreCase));
        }

        private BracketGraphic CreateBracketGraphic()
        {
            const float stride = 181;
            const float matchWidth = 164;
            var graph = new BracketGraphic(themes);
            graph.style.width = 744 * bracketZoom;
            graph.style.height = 577 * bracketZoom;
            var centers = new Dictionary<int, Vector2>();
            for (int i = 0; i < RoundNames.Length; i++)
            {
                Label title = Text(RoundNames[i], "match-round", "raised");
                Position(title, 8 + i * stride, 12, matchWidth);
                graph.Add(title);
            }
            foreach (Match match in Matches)
            {
                if (!MatchPasses(match))
                    continue;
                VisualElement card = CreateMatchCard(match);
                float x = 8 + match.Round * stride;
                Position(card, x, match.Top, matchWidth);
                centers.Add(match.Id, new Vector2(x, match.Top + (match.Round == 0 ? 68 : 40)));
                graph.Add(card);
            }
            Connect(17, 25);
            Connect(18, 25);
            Connect(19, 26);
            Connect(25, 29);
            Connect(26, 29);
            Connect(29, 30);
            return graph;

            void Connect(int from, int to)
            {
                if (centers.TryGetValue(from, out Vector2 start) && centers.TryGetValue(to, out Vector2 end))
                    graph.Connect((start + new Vector2(matchWidth, 0)) * bracketZoom, end * bracketZoom);
            }

            void Position(VisualElement element, float x, float y, float width)
            {
                element.style.position = UnityEngine.UIElements.Position.Absolute;
                element.style.left = x * bracketZoom;
                element.style.top = y * bracketZoom;
                element.style.width = width * bracketZoom;
            }
        }

        private VisualElement CreateMatchCard(Match match)
        {
            Button card = Button("", () =>
            {
                selectedMatch = match.Id;
                RenderPage();
                if (!compact)
                    ScrollToMatch();
            });
            card.name = $"match-{match.Id}";
            card.AddToClassList("match");
            card.AddToClassList("panel");
            if (match.Id == 18)
                card.AddToClassList("gold-edge");
            if (match.Id == selectedMatch)
                card.AddToClassList("selected-match");
            var title = Row("between");
            title.Add(Text($"Матч {match.Id}", "card-title"));
            title.Add(Text(match.Status, "chip", match.Id == 18 ? "accent-fill" : "raised",
                match.Id == 17 ? "gold-text" : "plain"));
            card.Add(title);
            for (int i = 0; i < match.Entries.Length; i++)
            {
                bool winner = match.Id == 17 && i == match.Entries.Length - 1;
                card.Add(Text(match.Entries[i], "match-name",
                    winner || (match.Id == 18 && i == 0) ? "raised" : "plain",
                    winner ? "gold-text" : "plain"));
            }
            return card;
        }

        private void RenderMatchDetail(VisualElement detail, Match match)
        {
            detail.Clear();
            detail.Add(Text($"Матч {match.Id}", "section-title"));
            detail.Add(Text($"Раунд · {RoundNames[match.Round]}", "muted"));
            detail.Add(Text(match.Status, "chip", "raised", match.Id == 18 ? "gold-text" : "plain"));
            detail.Add(Rule());
            detail.Add(Text("Участники", "card-title"));
            foreach (string entry in match.Entries)
                detail.Add(match.Id == 18 ? TableRow(entry, "25 %") : TableRow(entry));
            detail.Add(Rule());
            detail.Add(Text("Победитель пройдёт в следующий раунд.", "muted"));
            detail.Add(Actions(Button("Показать на колесе", () =>
            {
                if (match.Id == 18 && bracketOrigin == Screen.Wheel && CurrentSession != null)
                    Navigate(Screen.Wheel);
                else
                    Notify("Просмотр матча", "Матч из демонстрационной сетки. Можно вернуться к текущей крутке через шапку.");
            }, "primary")));
        }

        private void BuildStoredBracket(VisualElement content, WheelSession session)
        {
            content.AddToClassList("bracket-page");
            Header(content, compact ? "Сетка" : $"Сетка · {session.Pack}", Button(
                bracketOrigin == Screen.History ? "К истории" : "К колесу",
                () => Navigate(bracketOrigin), "primary", "arrow-left"));

            var layout = Element("bracket-layout");
            VisualElement canvas = compact ? Element("bracket-compact") : new ScrollView(ScrollViewMode.VerticalAndHorizontal);
            if (!compact)
            {
                canvas.AddToClassList("bracket-scroll");
                canvas.AddToClassList("edge");
            }
            layout.Add(canvas);
            var detail = Card("bracket-detail");
            layout.Add(detail);

            var rounds = session.Matches.GroupBy(match => match.Round).ToArray();
            int current = session.Active ? session.NextMatch : -1;
            var toolbar = Element("toolbar");
            toolbar.Add(Search("Найти тайтл", bracketSearch, value =>
            {
                bracketSearch = value;
                Refresh();
            }));
            if (current >= 0)
                toolbar.Add(Button("К текущему матчу", () =>
                {
                    selectedMatch = current + 1;
                    roundIndex = session.Matches[current].Round;
                    bracketSearch = "";
                    RenderPage();
                    ScrollToMatch();
                }, "primary"));
            if (!compact)
            {
                toolbar.Add(Button("−", () => Zoom(-0.15f)));
                toolbar.Add(Button("+", () => Zoom(0.15f)));
            }
            content.Add(toolbar);
            if (compact)
            {
                var roundsScroll = new ScrollView(ScrollViewMode.Horizontal);
                roundsScroll.AddToClassList("bracket-name-scroll");
                var buttons = Row("bracket-tabs");
                foreach (var group in rounds)
                {
                    int round = group.Key;
                    buttons.Add(Button(RoundTitle(group.First()), () =>
                    {
                        roundIndex = round;
                        RenderPage();
                    }, round == roundIndex ? "gold" : "small"));
                }
                roundsScroll.Add(buttons);
                content.Add(roundsScroll);
            }
            content.Add(layout);
            Refresh();

            void Zoom(float change)
            {
                bracketZoom = Mathf.Clamp(bracketZoom + change, 0.7f, 1.6f);
                Refresh();
            }

            void Refresh()
            {
                canvas.Clear();
                detail.Clear();
                if (selectedMatch > 0 && selectedMatch <= session.Matches.Count)
                {
                    int index = selectedMatch - 1;
                    WheelMatch match = session.Matches[index];
                    detail.Add(Text($"Матч {selectedMatch}", "section-title"));
                    detail.Add(Text(RoundTitle(match), "muted"));
                    detail.Add(Text(MatchStatus(match, index), "chip", "raised"));
                    detail.Add(Rule());
                    foreach (MatchSlot slot in match.Slots)
                        detail.Add(Text(SlotName(slot), session.Resolve(slot) == match.Winner && match.Winner >= 0 ? "gold-text" : "text"));
                    if (index == current)
                    {
                        foreach (WheelOption option in session.Options())
                            detail.Add(TableRow(session.Candidates[option.Index].Name, Probability(option.SpinChance)));
                        detail.Add(Button("К колесу", () => Navigate(Screen.Wheel), "primary"));
                    }
                }

                var graph = new BracketGraphic(themes);
                const float stride = 226;
                const float width = 206;
                if (!compact)
                    graph.style.width = (stride * rounds.Length + 12) * bracketZoom;
                var positions = new Dictionary<int, Vector2>();
                var offsets = rounds.Select(_ => 53f).ToArray();
                for (int i = 0; i < session.Matches.Count; i++)
                {
                    WheelMatch match = session.Matches[i];
                    if (compact && bracketSearch.Length == 0 && match.Round != roundIndex)
                        continue;
                    if (bracketSearch.Length != 0 && !match.Slots.Any(slot => LibraryMatches(SlotName(slot), bracketSearch)))
                        continue;

                    int index = i;
                    var card = Button("", () =>
                    {
                        selectedMatch = index + 1;
                        roundIndex = match.Round;
                        Refresh();
                        if (!compact)
                            ScrollToMatch();
                        else
                            pageScroll.schedule.Execute(() => pageScroll.ScrollTo(detail));
                    });
                    card.name = $"match-{i + 1}";
                    card.AddToClassList("match");
                    card.AddToClassList("panel");
                    card.EnableInClassList("gold-edge", i == current || i + 1 == selectedMatch);
                    var heading = Row("between");
                    heading.Add(Text($"Матч {i + 1}", "card-title"));
                    heading.Add(Text(MatchStatus(match, i), "chip", i == current ? "accent-fill" : "raised"));
                    card.Add(heading);
                    foreach (MatchSlot slot in match.Slots)
                        card.Add(Text(SlotName(slot), "match-name",
                            session.Resolve(slot) == match.Winner && match.Winner >= 0 ? "gold-text" : "plain"));
                    if (compact)
                        canvas.Add(card);
                    else
                    {
                        float y = offsets[match.Round];
                        float x = 8 + match.Round * stride;
                        Place(card, x, y);
                        positions.Add(i, new Vector2(x, y + 22));
                        offsets[match.Round] += 56 + match.Slots.Count * 32;
                        graph.Add(card);
                    }
                }
                if (!compact)
                {
                    foreach (var group in rounds)
                    {
                        var title = Text(RoundTitle(group.First()), "match-round", "raised");
                        Place(title, 8 + group.Key * stride, 12);
                        graph.Add(title);
                    }
                    foreach (var position in positions)
                    {
                        foreach (MatchSlot slot in session.Matches[position.Key].Slots)
                        {
                            if (positions.TryGetValue(slot.Match, out Vector2 start))
                                graph.Connect((start + new Vector2(width, 0)) * bracketZoom, position.Value * bracketZoom);
                        }
                    }
                    graph.style.height = Mathf.Max(460, offsets.Max()) * bracketZoom;
                    canvas.Add(graph);
                }
                if (positions.Count == 0 && !compact && bracketSearch.Length != 0 || compact && canvas.childCount == 0)
                    canvas.Add(Text("Матчи не найдены.", "muted"));
                themes.Apply(layout);

                void Place(VisualElement element, float x, float y)
                {
                    element.style.position = Position.Absolute;
                    element.style.left = x * bracketZoom;
                    element.style.top = y * bracketZoom;
                    element.style.width = width * bracketZoom;
                }
            }

            string SlotName(MatchSlot slot)
            {
                int candidate = session.Resolve(slot);
                return candidate >= 0 ? session.Candidates[candidate].Name : $"Победитель матча {slot.Match + 1}";
            }

            string MatchStatus(WheelMatch match, int index) => match.Winner >= 0
                ? (match.Slots.Count == 1 ? "Автопроход" : "Завершён")
                : index == current ? "Текущий" : "Не начался";
        }

        private static string RoundTitle(WheelMatch match) => match.Stage == MatchStage.Qualification
            ? $"{RoundNames[(int)match.Stage]} {match.Round + 1}" : RoundNames[(int)match.Stage];

        private void ScrollToMatch()
        {
            ScrollView scroll = pageScroll;
            scroll.schedule.Execute(() =>
            {
                VisualElement match = scroll.Q($"match-{selectedMatch}");
                if (match == null)
                    return;
                ScrollView bracket = scroll.Q<ScrollView>(className: "bracket-scroll");
                if (bracket != null)
                    bracket.ScrollTo(match);
                else
                    scroll.ScrollTo(match);
            });
        }
    }
}
