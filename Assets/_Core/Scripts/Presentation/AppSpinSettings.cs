using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using AnimeWheel.Domain;
using AnimeWheel.Infrastructure;
using UnityEngine;
using UnityEngine.UIElements;

namespace AnimeWheel.Presentation
{
    internal sealed partial class AnimeWheelUi
    {
        private SpinTimings spinTimings = new();
        private bool useExternalRandom = true;
        private bool randomBusy;
        private bool disposed;
        private CancellationTokenSource randomRequest;
        private readonly CancellationTokenSource lifetime = new();
        private readonly RandomOrgClient randomOrg = new();
        private string quotaStatus;

        private void OpenTimingEditor(bool tournament)
        {
            VisualElement dialog = Dialog(tournament ? "Тайминги стадий" : "Тайминги выбывания");
            SpinTimings edited = spinTimings.Copy();
            var rows = Element();
            dialog.Add(Text(tournament ? "От и до в секундах" : "Порог участников, от и до в секундах", "muted"));
            dialog.Add(rows);
            var message = Text("", "error-text");
            dialog.Add(message);
            dialog.Add(Actions(Button("По умолчанию", () =>
            {
                var defaults = new SpinTimings();
                if (tournament)
                    edited.Tournament = defaults.Tournament;
                else
                    edited.Elimination = defaults.Elimination;
                Refresh();
            }), Button("Применить", () =>
            {
                if (!tournament)
                    edited.Elimination = edited.Elimination.OrderByDescending(rule => rule.From).ToList();
                if (!edited.Valid())
                {
                    message.text = tournament ? "Укажите диапазоны от 1 до 300 секунд."
                        : "Пороги должны различаться и начинаться с 2. К финалу обе границы времени могут только расти.";
                    return;
                }
                spinTimings = edited;
                customDuration = false;
                CloseOverlay();
                RenderPage();
            }, "primary")));
            Refresh();

            void Refresh()
            {
                rows.Clear();
                var rules = tournament ? edited.Tournament : edited.Elimination;
                foreach (TimingRule rule in rules)
                {
                    var row = Row("actions");
                    if (tournament)
                        row.Add(Text(RoundNames[rule.From], "grow"));
                    else
                        row.Add(TimingField(rule.From, "От числа участников", value => rule.From = value));
                    row.Add(TimingField(rule.Min, "Минимум секунд", value => rule.Min = value));
                    row.Add(TimingField(rule.Max, "Максимум секунд", value => rule.Max = value));
                    if (!tournament)
                        row.Add(Button("Удалить", () => { rules.Remove(rule); Refresh(); }, "flat"));
                    rows.Add(row);
                }
                if (!tournament)
                    rows.Add(Button("Добавить порог", () =>
                    {
                        rules.Add(new TimingRule(2, 45, 60));
                        Refresh();
                    }, "gold", "add"));
                message.text = "";
                themes.Apply(dialog);
            }
        }

        private static TextField TimingField(int value, string label, Action<int> set)
        {
            TextField field = Field(value.ToString(CultureInfo.InvariantCulture));
            field.style.width = 74;
            field.tooltip = label;
            field.RegisterValueChangedCallback(evt => set(int.TryParse(evt.newValue, out int number) ? number : 0));
            return field;
        }

        private void OpenPresets()
        {
            VisualElement dialog = Dialog("Пресеты крутки");
            TextField name = Field();
            var message = Text("", "error-text");
            dialog.Add(FieldLine("Название", name));
            dialog.Add(message);
            dialog.Add(Button("Сохранить текущие настройки", () =>
            {
                string title = name.value.Trim();
                if (title.Length == 0 || !ReadDuration(out int min, out int max) ||
                    weights.Values.Any(weight => weight < 1 || weight > 1000))
                {
                    message.text = "Проверьте название, длительность и веса.";
                    return;
                }
                var preset = new SessionPreset
                {
                    Name = title, Pack = sessionPack, GroupId = database.Data.FindGroup(sessionPack)?.Id,
                    Mode = (WheelMode)Array.IndexOf(Modes, sessionMode), GroupSize = groupSize,
                    MinimumSeconds = min, MaximumSeconds = max, IncludeWatched = includeWatched,
                    AnimeSource = animeDraft, Automatic = startAutomatic, External = useExternalRandom,
                    UseWeights = useWeights, Timings = spinTimings.Copy(),
                    Entries = sessionPack == OwnPack ? DraftCandidates(false) : new List<WheelCandidate>(),
                    Weights = weights.Select(pair => new CandidateWeight { Id = pair.Key, Value = pair.Value }).ToList()
                };
                int existing = database.Data.Presets.FindIndex(item => LibraryKey(item.Name) == LibraryKey(title));
                if (ChangeData(() =>
                {
                    if (existing < 0)
                        database.Data.Presets.Add(preset);
                    else
                    {
                        preset.Id = database.Data.Presets[existing].Id;
                        database.Data.Presets[existing] = preset;
                    }
                }))
                    OpenPresets();
            }, "primary"));

            foreach (SessionPreset preset in database.Data.Presets)
            {
                var card = Card();
                card.Add(Text(preset.Name, "card-title"));
                card.Add(Text($"{preset.Pack} · {ModeName(preset.Mode)}", "muted"));
                card.Add(Actions(Button("Загрузить", () => ApplyPreset(preset), "gold"), Button("Удалить", () =>
                {
                    var confirmation = Dialog("Удалить пресет?");
                    confirmation.Add(Text(preset.Name));
                    confirmation.Add(Actions(Button("Отмена", OpenPresets), Button("Удалить", () =>
                    {
                        if (ChangeData(() => database.Data.Presets.Remove(preset)))
                            OpenPresets();
                    }, "gold")));
                }, "", "trash")));
                dialog.Add(card);
            }
            themes.Apply(dialog);
        }

        private void ApplyPreset(SessionPreset preset)
        {
            CatalogGroup source = database.Data.Groups.Find(group => group.Id == preset.GroupId);
            PrepareSession(source?.Name ?? preset.Pack, ModeName(preset.Mode));
            groupSize = preset.GroupSize;
            minimumSeconds = preset.MinimumSeconds.ToString(CultureInfo.InvariantCulture);
            maximumSeconds = preset.MaximumSeconds.ToString(CultureInfo.InvariantCulture);
            customDuration = preset.MinimumSeconds > 0;
            animeDraft = preset.AnimeSource;
            includeWatched = preset.IncludeWatched;
            startAutomatic = preset.Automatic;
            useExternalRandom = preset.External;
            spinTimings = preset.Timings?.Copy() ?? new SpinTimings();
            if (sessionPack == OwnPack)
                LoadDraft(preset.Entries);
            useWeights = preset.UseWeights;
            foreach (CandidateWeight item in preset.Weights)
                weights[item.Id] = item.Value;
            CloseOverlay();
            RenderPage();
        }

        private void AskRandomSource(WheelSession session)
        {
            if (randomBusy)
                return;
            if (!session.ExternalRequested)
            {
                _ = LaunchSession(session);
                return;
            }
            VisualElement dialog = Dialog("Проверяемая крутка");
            dialog.Add(Text("Хэш параметров", "card-title"));
            TextField hash = Field(session.ManifestHash);
            hash.isReadOnly = true;
            dialog.Add(hash);
            TextField friend = Field();
            friend.maxLength = 128;
            dialog.Add(FieldLine("Код друга (необязательно)", friend));
            var open = Button("Запустить", () =>
            {
                session.FriendCode = friend.value.Trim().Normalize(NormalizationForm.FormC);
                _ = LaunchSession(session);
            }, "primary");
            dialog.Add(Actions(Button("Отмена", CloseOverlay), open));
            themes.Apply(dialog);
        }

        private async Task LaunchSession(WheelSession session)
        {
            if (randomBusy || disposed)
                return;
            randomBusy = true;
            using var request = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
            randomRequest = request;
            try
            {
                if (session.ExternalRequested)
                {
                    VisualElement dialog = Dialog("Подключение к RANDOM.ORG");
                    dialog.Add(Text("Проверяем доступность источника.", "muted"));
                    dialog.Add(Button("Продолжить локально", request.Cancel, "gold"));
                    try
                    {
                        await randomOrg.CheckQuota(request.Token);
                    }
                    catch (Exception exception) when (exception is IOException or OperationCanceledException)
                    {
                        session.RandomFailure = request.IsCancellationRequested ? "Выбран локальный источник." : exception.Message;
                    }
                }
                await randomOrg.Generate(session, session.InitializeDraw, request.Token);
                if (disposed)
                    return;
                if (!ChangeData(() =>
                {
                    WheelSession previous = ActiveSession;
                    if (previous != null)
                    {
                        if (previous.Pending != null)
                            previous.Apply(previous.Pending.Number);
                        if (previous.Active)
                            previous.Interrupted = true;
                    }
                    database.Data.Sessions.Add(session);
                }))
                    return;
                OpenWheel(session);
                automatic = session.Automatic;
            }
            catch (Exception exception) when (exception is ArgumentException or FormatException or InvalidOperationException)
            {
                if (!disposed)
                    Notify("Ошибка запуска", exception.Message);
            }
            finally
            {
                randomRequest = null;
                randomBusy = false;
                if (!disposed && currentScreen == Screen.Wheel)
                    RenderPage();
            }
        }

        private static string RandomSourceLabel(WheelSession session) =>
            session.ExternalCursor > 0
                ? (string.IsNullOrEmpty(session.RandomFailure) ? "RANDOM.ORG" : "Смешанный источник")
                : session.ExternalRequested && string.IsNullOrEmpty(session.RandomFailure)
                    ? "RANDOM.ORG · ожидание чисел" : "Локальный источник";

        private void AddRandomStatus(VisualElement content)
        {
            var status = Text(quotaStatus ?? "Доступность будет проверена перед запуском.", "small", "muted");
            var check = Button("Проверить RANDOM.ORG", null, "gold");
            check.clicked += async () =>
            {
                check.SetEnabled(false);
                status.text = "Проверяем RANDOM.ORG…";
                try
                {
                    await randomOrg.CheckQuota(lifetime.Token);
                    quotaStatus = "RANDOM.ORG доступен.";
                }
                catch (IOException)
                {
                    quotaStatus = "RANDOM.ORG недоступен. Будет использован локальный генератор.";
                }
                catch (OperationCanceledException) { }
                finally
                {
                    if (!disposed)
                    {
                        status.text = quotaStatus;
                        check.SetEnabled(true);
                    }
                }
            };
            content.Add(status);
            content.Add(check);
        }

        private void OpenAuditImport()
        {
            VisualElement dialog = Dialog("Проверить журнал JSON");
            AddListImport<WheelSession>(dialog, (text, csv) =>
            {
                if (csv)
                    throw new FormatException("Журнал крутки загружается из JSON.");
                var session = JsonUtility.FromJson<WheelSession>(text.Trim().TrimStart('\ufeff'));
                if (session == null || string.IsNullOrWhiteSpace(session.Id) ||
                    session.Candidates == null || session.Candidates.Count == 0)
                    throw new FormatException("В файле отсутствует журнал крутки.");
                return session;
            }, session => $"{session.Pack} · {session.Candidates.Count} участников",
                session =>
                {
                    VisualElement results = Dialog("Проверка крутки");
                    BuildAuditControls(results, session);
                    themes.Apply(results);
                }, true);
        }

        private void BuildAuditControls(VisualElement target, WheelSession session)
        {
            var results = Card("library-checks");
            bool manifest = WheelAudit.ManifestMatches(session);
            bool replay = WheelAudit.Replays(session);
            AddHistoryCheck(results, string.IsNullOrEmpty(session.ManifestHash) ? "Манифест отсутствует в старом журнале"
                : manifest ? "Хэш параметров совпадает" : "Хэш параметров изменился", manifest);
            AddHistoryCheck(results, replay ? "Исходы воспроизведены по журналу" : "Журнал и результат расходятся", replay);
            bool hasExternal = replay && WheelAudit.ExternalEvents(session).Any();
            Label status = Text(hasExternal ? "Внешние числа ожидают сверки" : "Локальные числа сверяются по журналу", "notice", "edge");
            results.Add(status);
            var compare = Button("Сверить с RANDOM.ORG", null, "primary");
            if (hasExternal && manifest)
            {
                compare.clicked += async () =>
                {
                    compare.SetEnabled(false);
                    status.text = "Сверяем внешние числа…";
                    try
                    {
                        status.text = await randomOrg.Verify(session, lifetime.Token)
                            ? "Внешние числа совпадают" : "Внешние числа расходятся";
                    }
                    catch (IOException)
                    {
                        status.text = "Ожидает сверки. Повторите после восстановления связи.";
                    }
                    catch (OperationCanceledException) { }
                    finally
                    {
                        compare.SetEnabled(true);
                    }
                };
                target.Add(results);
                target.Add(compare);
                target.Add(Button("Показать ссылки на блоки", () =>
                {
                    var indices = new SortedSet<int>();
                    foreach (var item in WheelAudit.ExternalEvents(session))
                    {
                        int end = (item.offset + item.words.Count - 1) / RandomOrgClient.BlockSize;
                        for (int index = item.offset / RandomOrgClient.BlockSize; index <= end; index++)
                            indices.Add(index);
                    }
                    string links = string.Join("\n", indices.Select(index => RandomOrgClient.BlockUrl(WheelAudit.BatchId(session, index))));
                    ShowDatabaseJson("Блоки RANDOM.ORG", links);
                }, "", "journal"));
            }
            else
                target.Add(results);
            target.Add(Actions(Button("Экспорт проверки", () => ExportList(JsonUtility.ToJson(session, true), false), "gold", "download")));
        }
    }
}
