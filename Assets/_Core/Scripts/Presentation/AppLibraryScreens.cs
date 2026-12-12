using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using AnimeWheel.Domain;
using AnimeWheel.Infrastructure;
using UnityEngine.UIElements;

namespace AnimeWheel.Presentation
{
    internal sealed partial class AnimeWheelUi
    {
        private static readonly string[] WatchStatuses = { "Не начато", "Смотрю", "Просмотрено" };
        private static readonly string[] CatalogFilters = { "Все", "Не начато", "Смотрю", "Просмотрено", "Замороженные" };
        private static readonly string[] HistoryModes = { "Все режимы", "Обычное", "На выбывание", "Батл рояль" };
        private static readonly string[] HistoryTabs = { "Результаты", "Журнал", "Проверка" };
        private const string AllCatalogPacks = "Все паки";
        private const string NoCatalogPack = "Без пака";
        private const string SampleImport = "Ван-Пис # Никита\nАфросамурай # Свит\nКоносуба#Никита";

        private List<CatalogTitle> catalogTitles => database.Data.Titles;
        private readonly List<CatalogTitle> sampleTitles = new()
        {
            new("Шёпот сердца", "Никита"),
            new("Коносуба", "Свит", "Смотрю"),
            new("Афросамурай", "Свит") { Frozen = true },
            new("Адский рай", "Свит"),
            new("JoJo", "Влад", "Просмотрено")
        };
        private CatalogTitle catalogSelection;
        private bool catalogSelectionInitialized;
        private bool catalogDetailsVisible = true;
        private bool catalogByName;
        private bool catalogReverseName;
        private string catalogFilter = CatalogFilters[0];
        private string catalogPack = AllCatalogPacks;
        private string catalogQuery = string.Empty;
        private string historyQuery = string.Empty;
        private string historyMode = HistoryModes[0];
        private string historyTab = HistoryTabs[2];
        private bool historyCompactVerification;
        private bool historyDetailsVisible = true;
        private bool historyCompactSearch;
        private LibrarySession historySelection;

        private static readonly LibrarySession[] SampleHistory =
        {
            new("10 декабря", "21:15", "Аниме", "Батл рояль", 400, "Коносуба", "Свит", "RANDOM.ORG"),
            new("9 декабря", "19:40", "Рамены", "Обычное", 8, "Мисо", "", "Локальный источник"),
            new("8 декабря", "20:05", "Аниме", "На выбывание", 16, "", "", "Смешанный источник")
        };

        private sealed class LibrarySession
        {
            public LibrarySession(string date, string time, string pack, string mode, int count,
                string winner, string adviser, string source)
            {
                Date = date;
                Time = time;
                Pack = pack;
                Mode = mode;
                Count = count;
                Winner = winner;
                Adviser = adviser;
                Source = source;
            }

            public string Date { get; }
            public string Time { get; }
            public string Pack { get; }
            public string Mode { get; }
            public int Count { get; }
            public string Winner { get; }
            public string Adviser { get; }
            public string Source { get; }
            public bool Completed => Winner.Length > 0;
            public string Status => Completed ? "Завершена" : "Прервана";
            public bool HasBracket => Mode == HistoryModes[3];
            public bool ExternalSource => Source == "RANDOM.ORG";
            public WheelSession Wheel { get; set; }
        }

        private static LibrarySession HistoryItem(WheelSession session)
        {
            DateTime date = DateTime.Parse(session.Created, null, DateTimeStyles.RoundtripKind).ToLocalTime();
            WheelCandidate winner = session.Winner < 0 ? null : session.Candidates[session.Winner];
            return new LibrarySession(date.ToString("d MMMM", CultureInfo.GetCultureInfo("ru-RU")), date.ToString("HH:mm"),
                session.Pack, ModeName(session.Mode), session.Candidates.Count, winner?.Name ?? "",
                winner?.Adviser ?? "", RandomSourceLabel(session)) { Wheel = session };
        }

        private void OpenSessionHistory(WheelSession session)
        {
            historySelection = HistoryItem(session);
            historyMode = HistoryModes[0];
            historyQuery = "";
            historyDetailsVisible = true;
            historyCompactVerification = false;
            historyTab = HistoryTabs[0];
            Navigate(Screen.History);
        }

        private sealed class ImportRow
        {
            public int Number { get; set; }
            public string Name { get; set; }
            public string Adviser { get; set; }
            public string Error { get; set; }
            public CatalogTitle Existing { get; set; }
            public bool Duplicate { get; set; }
        }

        private IEnumerable<CatalogTitle> VisibleCatalog() => showSamples
            ? catalogTitles.Concat(sampleTitles).GroupBy(title => LibraryKey(title.Name)).Select(group => group.First())
            : catalogTitles;

        private void BuildCatalog(VisualElement content)
        {
            if (!catalogSelectionInitialized)
            {
                catalogSelection = showSamples ? sampleTitles[2] : null;
                catalogSelectionInitialized = true;
            }

            Button add = Button(compact ? string.Empty : "Добавить", OpenCatalogEditor, "primary", "add");
            add.tooltip = "Добавить тайтл";
            if (compact)
            {
                Button menu = Button(string.Empty, OpenCatalogMenu, "flat", "more");
                menu.tooltip = "Действия и фильтры базы";
                Header(content, catalogName, add, menu);
            }
            else
            {
                Header(content, catalogName, add,
                    Button("Группы", OpenGroups, "", "catalog"),
                    Button("Импорт TXT", () => OpenImport(), "gold", "upload"),
                    Button("JSON / CSV", OpenCatalogTransfer, "gold", "download"));
            }

            VisualElement layout = Element("split");
            VisualElement main = Element("split-main");
            VisualElement rows = Element();
            VisualElement detail = Element("split-side", "catalog-side");
            VisualElement toolbar = Row("toolbar", "catalog-toolbar");
            toolbar.Add(Search("Название или советчик", catalogQuery, value =>
            {
                catalogQuery = value;
                RefreshCatalogRows(rows, detail);
            }));
            if (!compact)
                toolbar.Add(CatalogPacks(value =>
                {
                    catalogPack = value;
                    RefreshCatalogRows(rows, detail);
                }));
            main.Add(toolbar);

            VisualElement filters = Row("wrap", "catalog-filters");
            foreach (string filter in CatalogFilters)
            {
                Button choice = Button(filter, () =>
                {
                    catalogFilter = filter;
                    RenderPage();
                }, filter == catalogFilter ? "primary" : "small");
                choice.AddToClassList("catalog-filter");
                filters.Add(choice);
            }
            main.Add(filters);
            main.Add(rows);
            layout.Add(main);
            layout.Add(detail);
            content.Add(layout);
            RefreshCatalogRows(rows, detail);
        }

        private DropdownField CatalogPacks(Action<string> change)
        {
            string[] packs = new[] { AllCatalogPacks, NoCatalogPack }
                .Concat(database.Data.Groups.Select(group => group.Name))
                .Concat(showSamples ? new[] { "Аниме" } : Array.Empty<string>())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();
            if (!packs.Contains(catalogPack))
                catalogPack = AllCatalogPacks;
            return Dropdown(catalogPack, packs, change);
        }

        private void RefreshCatalogRows(VisualElement target, VisualElement details, CatalogTitle focus = null)
        {
            target.Clear();
            IEnumerable<CatalogTitle> titles = VisibleCatalog().Where(title =>
                (catalogPack == AllCatalogPacks || TitleInGroup(title, catalogPack)) &&
                (catalogFilter == CatalogFilters[0] || title.Status == catalogFilter ||
                    (catalogFilter == CatalogFilters[4] && title.Frozen)) &&
                (LibraryMatches(title.Name, catalogQuery) || LibraryMatches(title.Advisers, catalogQuery)));
            if (catalogByName)
            {
                titles = catalogReverseName
                    ? titles.OrderByDescending(title => title.Name, StringComparer.CurrentCultureIgnoreCase)
                    : titles.OrderBy(title => title.Name, StringComparer.CurrentCultureIgnoreCase);
            }

            CatalogTitle[] matches = titles.ToArray();
            if (matches.Length == 0)
            {
                VisualElement empty = Card("library-empty");
                bool hasTitles = VisibleCatalog().Any();
                empty.Add(Text(hasTitles ? "Тайтлы не найдены" : "В каталоге пока пусто", "card-title"));
                empty.Add(Text(hasTitles
                    ? "Измените запрос или выберите другой фильтр."
                    : "Добавьте тайтл вручную или импортируйте список TXT.", "muted"));
                if (!hasTitles)
                    empty.Add(Actions(Button("Импорт TXT", () => OpenImport(), "gold", "upload")));
                target.Add(empty);
                RefreshCatalogDetails(details, null);
                themes.Apply(target);
                return;
            }

            VisualElement table = Element("table", "edge", "catalog-table");
            if (!compact)
            {
                VisualElement head = Element("table-row", "table-head", "raised", "edge");
                Button sort = Button(catalogByName && catalogReverseName ? "Название ↓" : "Название ↑", () =>
                {
                    catalogReverseName = catalogByName && !catalogReverseName;
                    catalogByName = true;
                    RefreshCatalogRows(target, details);
                }, "flat");
                sort.AddToClassList("catalog-name-sort");
                head.Add(sort);
                foreach (string column in new[] { "Советчик", "Просмотр", "Допуск" })
                    head.Add(Text(column));
                table.Add(head);
            }

            foreach (CatalogTitle title in matches)
            {
                var row = new Button(() =>
                {
                    catalogSelection = title;
                    catalogDetailsVisible = true;
                    RefreshCatalogRows(target, details, title);
                });
                row.AddToClassList("table-row");
                row.AddToClassList("edge");
                row.AddToClassList("select-row");
                row.AddToClassList("library-select-button");
                row.tooltip = title.Name;
                if (title == catalogSelection && catalogDetailsVisible)
                {
                    row.AddToClassList("selected-row");
                    row.AddToClassList("gold-edge");
                    row.AddToClassList("raised");
                }

                if (compact)
                {
                    VisualElement labels = Element("catalog-cell-name");
                    labels.Add(Text(title.Name, "strong"));
                    string advisers = string.IsNullOrEmpty(title.Advisers) ? string.Empty : title.Advisers + " · ";
                    labels.Add(Text(advisers + title.Status, "small", "muted"));
                    row.Add(labels);
                    if (title.Frozen)
                        row.Add(CatalogFrostIcon());
                    row.Add(Text("›", "catalog-chevron"));
                }
                else
                {
                    row.Add(Text(title.Name, "strong", "catalog-cell-name"));
                    row.Add(Text(string.IsNullOrEmpty(title.Advisers) ? "—" : title.Advisers));
                    VisualElement status = Element("catalog-table-cell");
                    status.Add(LibraryChip(title.Status, title.Status == WatchStatuses[2] ? "gold-text" : null));
                    row.Add(status);
                    row.Add(Text(title.Frozen ? "Заморожен" :
                        title.Status == WatchStatuses[2] ? "Просмотрен" : "Участвует",
                        title.Frozen ? "gold-text" : "catalog-admission"));
                }
                table.Add(row);
                if (title == focus)
                    row.schedule.Execute(row.Focus);
            }
            target.Add(table);
            RefreshCatalogDetails(details, matches.Contains(catalogSelection) ? catalogSelection : null);
            themes.Apply(target);
        }

        private ThemeIcon CatalogFrostIcon()
        {
            var icon = new ThemeIcon(themes, "snowflake");
            icon.AddToClassList("catalog-frost");
            icon.AddToClassList("gold-text");
            return icon;
        }

        private void RefreshCatalogDetails(VisualElement target, CatalogTitle selection)
        {
            target.Clear();
            target.EnableInClassList("hidden", selection == null || !catalogDetailsVisible);
            if (selection == null || !catalogDetailsVisible)
                return;

            VisualElement detail = Card("detail", "catalog-detail");
            if (compact)
            {
                Button close = Button(string.Empty, () =>
                {
                    catalogDetailsVisible = false;
                    RenderPage();
                }, "flat", "chevron-up");
                close.AddToClassList("catalog-detail-handle");
                close.tooltip = "Свернуть карточку";
                detail.Add(close);
            }
            BuildCatalogEditor(detail, selection, RenderPage);
            target.Add(detail);
            themes.Apply(target);
        }

        private void OpenCatalogMenu()
        {
            VisualElement dialog = Dialog(catalogName);
            dialog.Add(FieldLine("Группа", CatalogPacks(value =>
            {
                catalogPack = value;
                CloseOverlay();
                RenderPage();
            })));
            dialog.Add(Button("Импорт TXT", () =>
            {
                CloseOverlay();
                OpenImport();
            }, "gold", "upload"));
            dialog.Add(Button("Группы", OpenGroups, "", "catalog"));
            dialog.Add(Button("JSON / CSV", () =>
            {
                CloseOverlay();
                OpenCatalogTransfer();
            }, "gold", "download"));
            themes.Apply(dialog);
        }

        private void OpenCatalogEditor()
        {
            VisualElement dialog = Dialog("Добавить тайтл");
            BuildCatalogEditor(dialog, null, () =>
            {
                CloseOverlay();
                RenderPage();
            });
            themes.Apply(dialog);
        }

        private void BuildCatalogEditor(VisualElement detail, CatalogTitle title, Action finish)
        {
            TextField name = Field(title?.Name ?? string.Empty);
            TextField advisers = Field(title?.Advisers ?? string.Empty);
            DropdownField status = Dropdown(title?.Status ?? WatchStatuses[0], WatchStatuses, _ => { });
            TextField started = Field(title?.Started ?? string.Empty);
            TextField finished = Field(title?.Finished ?? string.Empty);
            TextField pack = Field(title == null ? DefaultGroupName : string.Join(", ", TitleGroupNames(title)));
            TextField days = Field(LibraryDays(started.value, finished.value));
            days.isReadOnly = true;
            advisers.tooltip = "Укажите нескольких советчиков через запятую.";
            pack.tooltip = "Введите названия групп через запятую.";
            started.tooltip = finished.tooltip = "ГГГГ-ММ-ДД";
            started.textEdition.placeholder = finished.textEdition.placeholder = "—";
            started.RegisterValueChangedCallback(_ => days.SetValueWithoutNotify(LibraryDays(started.value, finished.value)));
            finished.RegisterValueChangedCallback(_ => days.SetValueWithoutNotify(LibraryDays(started.value, finished.value)));
            status.RegisterValueChangedCallback(change =>
            {
                string today = DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                if (change.newValue == WatchStatuses[1] && string.IsNullOrWhiteSpace(started.value))
                    started.value = today;
                if (change.newValue == WatchStatuses[2] && string.IsNullOrWhiteSpace(finished.value))
                    finished.value = today;
            });

            if (title == null)
                detail.Add(FieldLine("Название", name));
            else
            {
                VisualElement top = Row("catalog-detail-title");
                name.AddToClassList("catalog-title-input");
                name.tooltip = "Название тайтла";
                top.Add(name);
                if (compact && title.Frozen)
                    top.Add(LibraryChip("Заморожен", "gold-text"));
                detail.Add(top);
            }

            detail.Add(FieldLine("Советчики", advisers));
            detail.Add(FieldLine("Статус просмотра", status));
            detail.Add(FieldLine("Дата начала", started));
            detail.Add(FieldLine("Дата окончания", finished));
            detail.Add(FieldLine("Дней просмотра", days));
            detail.Add(FieldLine("Группы", pack));

            Label error = Text(string.Empty, "notice", "error-text", "error-edge", "hidden");
            detail.Add(error);
            if (title != null)
            {
                if (title.Frozen && !compact)
                {
                    VisualElement notice = Row("raised", "catalog-freeze-notice");
                    notice.Add(CatalogFrostIcon());
                    VisualElement labels = Element();
                    labels.Add(Text("Заморожен", "strong"));
                    labels.Add(Text("Не участвует в сессиях выбора.", "small", "muted"));
                    notice.Add(labels);
                    detail.Add(notice);
                }
                detail.Add(Button(title.Frozen ? "Разморозить" : "Заморозить", () =>
                {
                    if (ChangeData(() =>
                    {
                        StoreTitle(title);
                        title.Frozen = !title.Frozen;
                    }))
                        finish();
                }, "primary"));
            }

            detail.Add(Button("Сохранить", () =>
            {
                string titleName = name.value.Trim();
                string firstDay = started.value.Trim();
                string lastDay = finished.value.Trim();
                string[] groups = pack.value.Split(',').Select(item => item.Trim()).Where(item => item.Length > 0).ToArray();
                string message = null;
                if (titleName.Length == 0)
                    message = "Введите название тайтла.";
                else if (VisibleCatalog().Any(other => other != title && LibraryKey(other.Name) == LibraryKey(titleName)))
                    message = "Тайтл с таким названием уже в базе.";
                else if (!LibraryDate(firstDay, out DateTime first) || !LibraryDate(lastDay, out DateTime last))
                    message = "Введите даты в формате ГГГГ-ММ-ДД.";
                else if (firstDay.Length > 0 && lastDay.Length > 0 && last < first)
                    message = "Дата окончания должна быть не раньше даты начала.";
                else if (groups.Any(group => !GroupNameAvailable(group, database.Data.FindGroup(group))))
                    message = "Название группы совпадает с паком или системным пунктом.";
                if (message != null)
                {
                    error.text = message;
                    error.RemoveFromClassList("hidden");
                    return;
                }

                CatalogTitle entry = title ?? new CatalogTitle(titleName, string.Empty);
                if (!ChangeData(() =>
                {
                    entry.Name = titleName;
                    entry.Advisers = MergeLibraryAdvisers(string.Empty, advisers.value);
                    entry.Status = status.value;
                    entry.Started = firstDay;
                    entry.Finished = lastDay;
                    StoreTitle(entry);
                    SetTitleGroups(entry, groups);
                }))
                    return;
                if (title == null)
                {
                    catalogPack = AllCatalogPacks;
                    catalogFilter = CatalogFilters[0];
                    catalogQuery = string.Empty;
                }
                catalogSelection = entry;
                catalogDetailsVisible = true;
                finish();
            }, "gold"));
        }

        private void StoreTitle(CatalogTitle title)
        {
            if (!catalogTitles.Contains(title))
            {
                catalogTitles.Add(title);
                if (sampleTitles.Contains(title) && GroupNameAvailable("Аниме", database.Data.FindGroup("Аниме")))
                    database.Data.AddToGroup(title, "Аниме");
            }
        }


        private void ShowDatabaseJson(string title, string value)
        {
            VisualElement dialog = Dialog(title);
            TextField json = Field(value, true);
            json.isReadOnly = true;
            dialog.Add(json);
            dialog.Add(Button("Копировать", () => UnityEngine.GUIUtility.systemCopyBuffer = value, "primary"));
            themes.Apply(dialog);
        }

        private static Label LibraryChip(string value, string role = null)
        {
            Label chip = Text(value, "chip", "raised");
            if (role != null)
                chip.AddToClassList(role);
            return chip;
        }

        private static bool LibraryDate(string value, out DateTime date)
        {
            date = default;
            return string.IsNullOrWhiteSpace(value) ||
                DateTime.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date);
        }

        private static string LibraryDays(string started, string finished)
        {
            if (!string.IsNullOrWhiteSpace(started) && !string.IsNullOrWhiteSpace(finished) &&
                LibraryDate(started.Trim(), out DateTime first) && LibraryDate(finished.Trim(), out DateTime last) &&
                last >= first)
                return ((last - first).Days + 1).ToString(CultureInfo.InvariantCulture);
            return "—";
        }

        private static string LibraryKey(string value) => AnimeData.NameKey(value);

        private static bool LibraryMatches(string value, string query) =>
            LibraryKey(value).Contains(LibraryKey(query));

        private static string MergeLibraryAdvisers(string existing, string newAdvisers) =>
            string.Join(", ", (existing + "," + newAdvisers).Split(',')
                .Select(adviser => adviser.Trim()).Where(adviser => adviser.Length > 0).GroupBy(LibraryKey)
                .Select(group => group.First()));

        private void OpenImport(Action<string> accept = null)
        {
            bool toCatalog = accept == null;
            VisualElement dialog = Dialog(toCatalog ? "Импорт в каталог" : "Импорт списка");
            TextField groupName = toCatalog ? Field(DefaultGroupName) : null;
            if (toCatalog)
                dialog.Add(FieldLine("Группа", groupName));
            dialog.parent.AddToClassList("library-import-dialog");
            dialog.Add(Text("Источник списка", "card-title"));
            VisualElement sources = Row("table", "edge", "library-import-sources");
            VisualElement source = Element("library-import-source");
            TextField input = Field(showSamples ? SampleImport : string.Empty, true);
            input.tooltip = "Одна запись на строку. Формат «Название # Советчик».";
            input.textEdition.placeholder = "Название # Советчик";
            VisualElement preview = Element("import-preview");
            Label summary = Text(string.Empty, "notice", "raised", "strong");
            ImportRow[] rows = Array.Empty<ImportRow>();
            bool fileSource = false;
            bool portraitPreview = compact;
            Button apply = Button(toCatalog ? "Применить импорт" : "Использовать список", () =>
            {
                if (!toCatalog)
                {
                    string list = string.Join("\n", rows.Select(row =>
                        row.Adviser.Length == 0 ? row.Name : $"{row.Name} # {row.Adviser}"));
                    CloseOverlay();
                    accept(list);
                    return;
                }

                string group = groupName.value.Trim();
                if (!GroupNameAvailable(group, database.Data.FindGroup(group)))
                {
                    summary.text = "Введите свободное имя или имя существующей группы без запятых.";
                    return;
                }
                if (ChangeData(() => ApplyCatalogImport(rows, group)))
                {
                    CloseOverlay();
                    RenderPage();
                }
            }, "primary");

            void RefreshPreview()
            {
                rows = ParseLibraryImport(input.value, toCatalog);
                RenderImportRows(preview, rows, toCatalog);
                int errors = rows.Count(row => row.Error != null);
                int added = rows.Count(row => row.Error == null && !row.Duplicate && row.Existing == null);
                int matches = rows.Length - errors - added;
                summary.text = rows.Length == 0 ? "Введите или вставьте список."
                    : errors > 0 && compact ? $"Строк с ошибками {errors}"
                    : errors > 0 ? $"К добавлению {added}  ·  Совпадений {matches}  ·  Ошибок {errors}"
                    : $"К добавлению {added}  ·  Совпадений {matches}";
                summary.EnableInClassList("error-text", errors > 0);
                summary.EnableInClassList("error-edge", errors > 0);
                summary.EnableInClassList("gold-text", errors == 0);
                summary.EnableInClassList("edge", errors == 0);
                apply.SetEnabled(rows.Length > 0 && errors == 0);
                themes.Apply(preview);
                themes.Apply(summary);
            }

            void ShowSource(bool file)
            {
                fileSource = file;
                sources.Clear();
                sources.Add(Button("Файл TXT", () => ShowSource(true), file ? "primary" : "flat"));
                sources.Add(Button("Вставить текст", () => ShowSource(false), file ? "flat" : "primary"));
                source.Clear();
                if (file)
                {
                    if (files.IsAvailable)
                        source.Add(Button("Выбрать TXT", async () =>
                        {
                            try
                            {
                                var selected = await files.Pick(txtOnly: true);
                                if (selected == null || source.panel == null || !fileSource)
                                    return;
                                input.SetValueWithoutNotify(selected.Text);
                                ShowSource(false);
                                RefreshPreview();
                            }
                            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or DecoderFallbackException)
                            {
                                if (source.panel == null || !fileSource)
                                    return;
                                source.Add(Text("Не удалось прочитать TXT в кодировке UTF-8.", "error-text"));
                                themes.Apply(source);
                            }
                        }, "gold", "upload"));
                    else
                        source.Add(Text("Вставьте список как текст.", "notice", "muted", "edge"));
                }
                else
                {
                    source.Add(input);
                }
                bool ready = !file && rows.Length > 0 && rows.All(row => row.Error == null);
                apply.SetEnabled(ready);
                preview.EnableInClassList("hidden", file);
                summary.EnableInClassList("hidden", file);
                themes.Apply(sources);
                themes.Apply(source);
            }

            dialog.Add(sources);
            dialog.Add(source);
            dialog.Add(preview);
            dialog.Add(summary);
            VisualElement actions = Actions();
            actions.AddToClassList("library-import-footer");
            Button cancel = Button("Отмена", CloseOverlay);
            cancel.AddToClassList("only-desktop");
            actions.Add(cancel);
            actions.Add(apply);
            dialog.Add(actions);
            input.RegisterValueChangedCallback(_ => RefreshPreview());
            dialog.RegisterCallback<GeometryChangedEvent>(_ =>
            {
                if (portraitPreview == compact)
                    return;
                portraitPreview = compact;
                RefreshPreview();
                ShowSource(fileSource);
            });
            RefreshPreview();
            ShowSource(false);
            themes.Apply(dialog);
        }

        private ImportRow[] ParseLibraryImport(string input, bool toCatalog)
        {
            var seen = new HashSet<string>();
            Dictionary<string, CatalogTitle> titles = toCatalog
                ? VisibleCatalog().ToDictionary(title => LibraryKey(title.Name))
                : new Dictionary<string, CatalogTitle>();
            var rows = new List<ImportRow>();
            string[] lines = input.TrimStart('\uFEFF').Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                string text = lines[i].Trim();
                if (text.Length == 0)
                    continue;

                int hash = text.IndexOf('#');
                string name = hash < 0 ? text : text.Substring(0, hash).Trim();
                string adviser = hash < 0 ? string.Empty : text.Substring(hash + 1).Trim();
                bool valid = hash < 0 || (name.Length > 0 && adviser.Length > 0 &&
                    text[hash - 1] == ' ' && text[hash + 1] == ' ' && !adviser.Contains("#"));
                string key = LibraryKey(name);
                titles.TryGetValue(key, out CatalogTitle existing);
                rows.Add(new ImportRow
                {
                    Number = i + 1,
                    Name = name,
                    Adviser = adviser,
                    Error = valid ? null : "Проверьте разделитель « # »",
                    Existing = existing,
                    Duplicate = valid && !seen.Add(key)
                });
            }
            return rows.ToArray();
        }

        private void RenderImportRows(VisualElement preview, ImportRow[] rows, bool toCatalog)
        {
            preview.Clear();
            preview.Add(Text(compact ? "Предпросмотр" : "Предпросмотр и проверка", "card-title", "import-preview-heading"));
            if (rows.Length == 0)
                return;
            VisualElement table = Element("table", "edge", "library-import-table");
            if (!compact)
            {
                VisualElement head = Element("table-row", "table-head", "raised", "edge", "import-preview-line");
                head.Add(Text("Название", "strong"));
                head.Add(Text("Советчик"));
                head.Add(Text("Действие", "import-preview-action"));
                table.Add(head);
            }
            foreach (ImportRow row in rows)
            {
                VisualElement entry = Element("edge", "import-preview-entry");
                if (row.Error != null)
                {
                    entry.AddToClassList("error-edge");
                    entry.AddToClassList("import-preview-error");
                }
                VisualElement line = Element("table-row", "import-preview-line");
                VisualElement action = Element("import-preview-action");
                bool changesCatalog = toCatalog && !row.Duplicate && (row.Existing == null || AddsLibraryAdviser(row));
                Label disposition = LibraryChip(ImportDisposition(row, toCatalog), changesCatalog ? "gold-text" : null);
                if (changesCatalog)
                {
                    disposition.RemoveFromClassList("raised");
                    disposition.AddToClassList("gold-edge");
                }
                action.Add(disposition);
                string name = row.Name.Length > 0 ? row.Name : "—";
                string adviser = row.Adviser.Length > 0 ? row.Adviser : "—";
                if (compact)
                {
                    VisualElement labels = Element("grow");
                    labels.Add(Text(name, "strong"));
                    labels.Add(Text(adviser, "small", "muted"));
                    line.Add(labels);
                }
                else
                {
                    line.Add(Text(name, "strong"));
                    line.Add(Text(adviser));
                }
                line.Add(action);
                entry.Add(line);
                if (row.Error != null)
                    entry.Add(Text($"Строка {row.Number}. {row.Error}", "small", "error-text", "import-preview-message"));
                table.Add(entry);
            }
            if (rows.Length > 6)
            {
                var scroll = new ScrollView { horizontalScrollerVisibility = ScrollerVisibility.Hidden };
                scroll.AddToClassList("library-import-scroll");
                scroll.Add(table);
                preview.Add(scroll);
            }
            else
                preview.Add(table);
        }

        private static string ImportDisposition(ImportRow row, bool toCatalog)
        {
            if (row.Duplicate)
                return "Повтор в списке";
            if (!toCatalog)
                return "В список";
            if (row.Existing == null)
                return "Добавить";
            if (AddsLibraryAdviser(row))
                return "Добавить советчика";
            return row.Existing.Frozen ? "Уже в базе · заморожен" : "Уже в базе";
        }

        private static bool AddsLibraryAdviser(ImportRow row) =>
            row.Existing != null && MergeLibraryAdvisers(row.Existing.Advisers, row.Adviser) != row.Existing.Advisers;

        private void ApplyCatalogImport(IEnumerable<ImportRow> rows, string group)
        {
            var byName = VisibleCatalog().ToDictionary(title => LibraryKey(title.Name));
            foreach (ImportRow row in rows)
            {
                string key = LibraryKey(row.Name);
                if (byName.TryGetValue(key, out CatalogTitle existing))
                {
                    existing.Advisers = MergeLibraryAdvisers(existing.Advisers, row.Adviser);
                    StoreTitle(existing);
                }
                else
                {
                    var added = new CatalogTitle(row.Name, MergeLibraryAdvisers(string.Empty, row.Adviser));
                    StoreTitle(added);
                    byName.Add(key, added);
                }
                database.Data.AddToGroup(byName[key], group);
            }
            catalogQuery = string.Empty;
            catalogFilter = CatalogFilters[0];
            catalogPack = AllCatalogPacks;
        }

        private void BuildHistory(VisualElement content)
        {
            if (compact)
            {
                Button searchButton = Button(string.Empty, () =>
                {
                    historyCompactSearch = !historyCompactSearch;
                    RenderPage();
                }, "flat", "search");
                searchButton.tooltip = "Поиск и фильтр истории";
                Header(content, "История круток", searchButton, Button("", OpenAuditImport, "flat", "upload", "Проверить журнал JSON"));
            }
            else
                Header(content, "История круток", Button("Проверить журнал JSON", OpenAuditImport, "gold", "upload"));

            VisualElement sessions = Element("history-list");
            VisualElement detail = Element("history-detail", "library-history-detail");
            if (!compact || historyCompactSearch)
            {
                VisualElement toolbar = Row("toolbar", "library-history-toolbar");
                toolbar.Add(Search("Поиск по сессиям (тайтл, режим, советчик)", historyQuery, value =>
                {
                    historyQuery = value;
                    RefreshHistory(sessions, detail);
                }));
                toolbar.Add(Dropdown(historyMode, HistoryModes, value =>
                {
                    historyMode = value;
                    RefreshHistory(sessions, detail);
                }));
                content.Add(toolbar);
                if (!compact)
                    content.Add(Rule());
            }
            VisualElement layout = Element("split");
            layout.Add(sessions);
            layout.Add(detail);
            content.Add(layout);
            RefreshHistory(sessions, detail);
        }

        private void RefreshHistory(VisualElement list, VisualElement detail, bool focusSelection = false)
        {
            list.Clear();
            detail.Clear();
            LibrarySession[] entries = database.Data.Sessions.Where(session => !session.Active)
                .Reverse().Select(HistoryItem).Concat(showSamples ? SampleHistory : Array.Empty<LibrarySession>()).ToArray();
            LibrarySession[] matches = entries.Where(session =>
                (historyMode == HistoryModes[0] || session.Mode == historyMode) &&
                LibraryMatches($"{session.Winner} {session.Adviser} {session.Mode} {session.Pack}", historyQuery))
                .ToArray();
            if (matches.Length == 0)
            {
                VisualElement empty = Card("library-empty");
                empty.Add(Text(entries.Length > 0 ? "Сессии не найдены" : "История пока пуста", "card-title"));
                empty.Add(Text(entries.Length > 0 ? "Измените запрос или выберите другой режим."
                    : "Завершённые и прерванные крутки появятся здесь.", "muted"));
                list.Add(empty);
                detail.AddToClassList("hidden");
                themes.Apply(list);
                return;
            }

            historySelection = matches.FirstOrDefault(session => session == historySelection ||
                session.Wheel != null && session.Wheel.Id == historySelection?.Wheel?.Id) ?? matches[0];
            foreach (LibrarySession session in matches)
            {
                var button = new Button(() =>
                {
                    historySelection = session;
                    historyDetailsVisible = true;
                    historyCompactVerification = false;
                    RefreshHistory(list, detail, true);
                });
                button.AddToClassList("library-history-card");
                button.AddToClassList("library-select-button");
                button.AddToClassList("session-card");
                button.AddToClassList("card");
                button.AddToClassList("edge");
                button.AddToClassList("panel");
                if (session == historySelection && historyDetailsVisible)
                {
                    button.AddToClassList("raised");
                    button.AddToClassList("gold-edge");
                }
                VisualElement heading = Row("between");
                heading.Add(Text($"{session.Date} · {session.Pack}", "card-title", "grow"));
                heading.Add(LibraryChip(session.Status));
                button.Add(heading);
                button.Add(Text(session.Mode, "muted"));
                VisualElement result = Row("wrap", "library-history-result");
                if (!compact)
                    result.Add(Text("Победитель:", "library-history-winner-label"));
                result.Add(Text(session.Completed ? session.Winner : "—", "strong", "gold-text"));
                if (!session.Completed)
                    result.Add(LibraryChip(session.Source, "gold-text"));
                button.Add(result);
                list.Add(button);
                if (focusSelection && session == historySelection)
                    button.schedule.Execute(button.Focus);
            }

            detail.EnableInClassList("hidden", !historyDetailsVisible);
            if (historyDetailsVisible)
                BuildHistoryDetail(detail, historySelection, () => RefreshHistory(list, detail));
            themes.Apply(list);
            themes.Apply(detail);
        }

        private void BuildHistoryDetail(VisualElement target, LibrarySession session, Action refresh)
        {
            VisualElement detail = Element("library-history-detail-body", "edge");
            target.Add(detail);
            if (compact)
            {
                Button back = Button("Назад к списку", () =>
                {
                    historyDetailsVisible = false;
                    refresh();
                }, "flat", "arrow-left");
                back.AddToClassList("library-history-back");
                detail.Add(back);
            }
            VisualElement heading = Row("between");
            heading.Add(Text(session.Completed ? session.Winner : "Сессия прервана", "heading", "grow"));
            heading.Add(LibraryChip(session.Status));
            detail.Add(heading);

            VisualElement metadata = Row("between", "library-history-meta");
            VisualElement facts = Element("grow");
            if (session.Adviser.Length > 0)
            {
                VisualElement adviser = Row();
                adviser.Add(Text("Советчик: ", "library-history-winner-label"));
                adviser.Add(Text(session.Adviser, "strong", "gold-text"));
                facts.Add(adviser);
            }
            facts.Add(Text($"{session.Count} участников · {session.Mode}"));
            metadata.Add(facts);
            metadata.Add(Text($"{session.Date}, {session.Time}", "muted"));
            detail.Add(metadata);

            VisualElement actions = Actions();
            actions.AddToClassList("library-history-actions");
            if (session.HasBracket)
                actions.Add(Button("Открыть сетку", () => OpenBracket(Screen.History), "primary", "grid"));
            if (compact)
                actions.Add(Button("Проверить результат", () =>
                {
                    historyCompactVerification = !historyCompactVerification;
                    refresh();
                }, "gold", "check"));
            else
            {
                actions.Add(Button("Повторить настройки", () =>
                {
                    if (session.Wheel != null)
                        RepeatSession(session.Wheel);
                    else
                        PrepareSession(session.Pack, session.Mode);
                    Navigate(Screen.Session);
                }, string.Empty, "settings"));
                CatalogTitle winner = session.Wheel?.Winner >= 0
                    ? catalogTitles.Find(title => title.Id == session.Wheel.Candidates[session.Wheel.Winner].Id)
                    : session.Wheel == null ? VisibleCatalog().FirstOrDefault(title => LibraryKey(title.Name) == LibraryKey(session.Winner))
                    : null;
                if (winner != null)
                    actions.Add(Button("Начать смотреть", () => StartLibraryWinner(winner), string.Empty, "play"));
            }
            detail.Add(actions);
            if (compact)
            {
                if (historyCompactVerification)
                    BuildHistoryVerification(detail, session);
                else
                    BuildHistorySource(detail, session);
                return;
            }

            detail.Add(Tabs(HistoryTabs, Array.IndexOf(HistoryTabs, historyTab), index =>
            {
                historyTab = HistoryTabs[index];
                refresh();
            }));
            if (historyTab == HistoryTabs[2])
            {
                BuildHistoryVerification(detail, session);
                return;
            }
            if (historyTab == HistoryTabs[1])
            {
                VisualElement journal = Card();
                journal.Add(Text("Журнал", "card-title"));
                if (session.Wheel != null)
                {
                    foreach (WheelStep step in session.Wheel.Journal)
                        journal.Add(Text(StepDescription(session.Wheel, step), "notice", "edge"));
                }
                else
                {
                    journal.Add(Text($"{session.Time}  ·  Сессия начата"));
                    journal.Add(Text(session.Completed ? $"Результат  ·  {session.Winner}" : "Сессия прервана"));
                }
                detail.Add(journal);
                return;
            }
            BuildHistorySource(detail, session);
        }

        private void StartLibraryWinner(CatalogTitle winner)
        {
            if (!ChangeData(() =>
            {
                StoreTitle(winner);
                winner.Status = WatchStatuses[1];
                if (winner.Started.Length == 0)
                    winner.Started = DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            }))
                return;
            catalogSelection = winner;
            catalogSelectionInitialized = true;
            catalogDetailsVisible = true;
            catalogQuery = string.Empty;
            catalogPack = AllCatalogPacks;
            catalogFilter = CatalogFilters[0];
            Navigate(Screen.Catalog);
        }

        private void BuildHistorySource(VisualElement detail, LibrarySession session)
        {
            VisualElement sources = Element("library-history-source");
            sources.Add(Text("Источник"));
            VisualElement options = Row("wrap");
            options.Add(LibraryChip(session.Source, "gold-text"));
            if (session.HasBracket)
                options.Add(Button("Сетка сессии", () => OpenBracket(Screen.History), "small"));
            sources.Add(options);
            detail.Add(sources);
        }

        private void BuildHistoryVerification(VisualElement detail, LibrarySession session)
        {
            if (session.Wheel != null)
            {
                BuildAuditControls(detail, session.Wheel);
                return;
            }
            VisualElement checks = Card("library-checks");
            bool complete = session.Completed;
            AddHistoryCheck(checks, "Параметры совпадают", true);
            AddHistoryCheck(checks, session.ExternalSource ? "Числа RANDOM.ORG совпадают" : session.Source,
                session.ExternalSource);
            AddHistoryCheck(checks, complete ? "Результат воспроизведён" : "Сессия прервана до результата", complete);
            detail.Add(checks);
            Label status = Text("Демонстрационные данные проверки", "small", "muted", "library-check-status");
            detail.Add(status);
            detail.Add(Actions(
                Button("Проверить снова", () => status.text = "Пример проверки обновлён", "primary"),
                Button("Экспорт проверки", () => OpenVerificationPreview(session), string.Empty, "download")));
        }

        private void AddHistoryCheck(VisualElement group, string label, bool success)
        {
            VisualElement row = Row("check-row", "edge");
            if (success)
            {
                var check = new ThemeIcon(themes, "check", true);
                check.AddToClassList("check-fill");
                row.Add(check);
            }
            else
                row.Add(Text("—", "strong", "center-text", "library-check-pending"));
            row.Add(Text(label, "strong", "grow"));
            group.Add(row);
        }

        private void OpenVerificationPreview(LibrarySession session)
        {
            VisualElement dialog = Dialog("Пример экспорта проверки");
            TextField json = Field(
                "{\n" +
                "  \"preview\": true,\n" +
                $"  \"source\": \"{session.Source}\",\n" +
                $"  \"winner\": \"{session.Winner}\"\n" +
                "}", true);
            json.isReadOnly = true;
            dialog.Add(json);
            Button copy = null;
            copy = Button("Копировать JSON", () =>
            {
                UnityEngine.GUIUtility.systemCopyBuffer = json.value;
                copy.Q<Label>().text = "Скопировано";
                copy.SetEnabled(false);
            }, "primary");
            dialog.Add(Actions(copy));
            themes.Apply(dialog);
        }
    }
}
