namespace LayoutGuard;

/// <summary>Russian, English and Ukrainian copy for the whole app.</summary>
internal static class Locale
{
    public const string Russian = "ru";
    public const string English = "en";
    public const string Ukrainian = "uk";

    private static readonly Dictionary<string, Dictionary<string, string>> Packs = new()
    {
        [Russian] = Ru(),
        [English] = En(),
        [Ukrainian] = Uk()
    };

    public static string Language { get; private set; } = Russian;

    public static event Action? Changed;

    public static string Detect()
    {
        string ui = System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
        return ui is English or Ukrainian or Russian ? ui : Russian;
    }

    public static void Use(string? language)
    {
        language = language is English or Ukrainian or Russian ? language : Detect();
        if (language == Language)
            return;

        Language = language;
        Changed?.Invoke();
    }

    public static string T(string key)
    {
        if (Packs[Language].TryGetValue(key, out string? value))
            return value;
        return Packs[English][key];
    }

    public static string GamesCount(int count, bool scanning, bool loadingCovers)
    {
        if (scanning)
            return T("games.scanning");
        if (count == 0)
            return T("games.none");
        if (loadingCovers)
            return T("games.covers");

        return CountPhrase(count);
    }

    public static string GamesHeader(int total, int enabled, bool scanning, bool covers)
    {
        if (scanning && total == 0)
            return T("games.header.scanning");
        if (scanning)
            return string.Format(T("games.header.more"), CountPhrase(total));
        if (total == 0)
            return T("games.header.empty");
        if (covers)
            return string.Format(T("games.header.covers"), CountPhrase(total), enabled);
        return string.Format(T("games.header.ready"), CountPhrase(total), enabled);
    }

    private static string CountPhrase(int count)
        => Language switch
        {
            English => count == 1 ? "1 game" : $"{count} games",
            Ukrainian => $"{count} {Plural(count, "гра", "гри", "ігор")}",
            _ => $"{count} {Plural(count, "игра", "игры", "игр")}"
        };

    public static string StatusOff() => T("status.off");
    public static string StatusNoWindow() => T("status.noWindow");
    public static string StatusSettings() => T("status.settings");
    public static string StatusGame(string process) => string.Format(T("status.game"), process);
    public static string StatusGameBack(string process) => string.Format(T("status.gameBack"), process);
    public static string StatusWindow(string process) => string.Format(T("status.window"), process);
    public static string StatusNoEnglish() => T("status.noEnglish");

    private static string Plural(int count, string one, string few, string many)
    {
        int n = Math.Abs(count) % 100;
        int n1 = n % 10;
        if (n is > 10 and < 20)
            return many;
        if (n1 == 1)
            return one;
        if (n1 is >= 2 and <= 4)
            return few;
        return many;
    }

    private static Dictionary<string, string> Ru() => new()
    {
        ["brand.tag"] = "раскладка под контролем",
        ["nav.games"] = "Игры",
        ["nav.settings"] = "Настройки",
        ["status.on"] = "Защита включена",
        ["status.off"] = "Защита выключена",
        ["status.on.sub"] = "English в играх",
        ["status.off.sub"] = "раскладка не меняется",
        ["games.title"] = "Игры",
        ["games.lead"] = "В этих окнах LayoutGuard держит английскую раскладку.",
        ["games.search"] = "Поиск игры…",
        ["games.add"] = "Добавить игру",
        ["games.scanning"] = "ищем установленные игры…",
        ["games.scanning.more"] = "Ищем игры в Steam, Epic, GOG, Xbox и Ubisoft.",
        ["games.none"] = "пока пусто",
        ["games.covers"] = "загружаем обложки…",
        ["games.header.scanning"] = "Ищем установленные игры…",
        ["games.header.more"] = "{0}  ·  ищем ещё…",
        ["games.header.empty"] = "Пока нет игр",
        ["games.header.covers"] = "{0}  ·  English включён для {1}  ·  загружаем обложки",
        ["games.header.ready"] = "{0}  ·  English включён для {1}",
        ["games.empty.scanning"] = "Ищем установленные игры в Steam, Epic, GOG,\nUbisoft, EA, Battle.net, Riot, Rockstar и Xbox.",
        ["games.empty.none"] = "Установленных игр не найдено.\n\nОни подтягиваются из лаунчеров сами.\nИли нажмите «Добавить игру».",
        ["games.empty.filter"] = "Ничего не найдено.\nПопробуйте изменить запрос.",
        ["settings.title"] = "Настройки",
        ["settings.lead"] = "Как программа ведёт себя в играх, при запуске Windows и на этом экране.",
        ["section.protect"] = "В играх",
        ["opt.protect"] = "Держать английскую раскладку",
        ["opt.protect.desc"] = "Главный выключатель. Пока он выключен, раскладка не меняется.",
        ["opt.detect"] = "Находить игры автоматически",
        ["opt.detect.desc"] = "Полноэкранные и безрамочные окна попадают в список сами.",
        ["opt.fallback"] = "Запасной Alt + Shift",
        ["opt.fallback.desc"] = "Если игра не приняла смену раскладки, отправить переключение Windows.",
        ["section.start"] = "Запуск",
        ["opt.open"] = "Открывать окно при запуске",
        ["opt.open.desc"] = "Выключите, чтобы программа сразу оставалась в трее.",
        ["opt.defaultEn"] = "Английский по умолчанию",
        ["opt.defaultEn.desc"] = "Один раз при старте Windows поставить English первой раскладкой.",
        ["opt.startup"] = "Запускать вместе с Windows",
        ["opt.startup.desc"] = "Программа будет в трее после входа в систему.",
        ["section.look"] = "Интерфейс",
        ["opt.language"] = "Язык",
        ["opt.language.desc"] = "Русский, English или українська. Меняется сразу.",
        ["opt.monitors"] = "Метка раскладки на всех мониторах",
        ["opt.monitors.desc"] = "Фиолетовая метка с текущей раскладкой у часов на панели задач каждого монитора.",
        ["section.check"] = "Проверка",
        ["opt.poll"] = "Как часто проверять окно",
        ["opt.poll.desc"] = "От 50 до 2000 мс. Меньше — быстрее реакция, чуть больше нагрузка.",
        ["opt.poll.unit"] = "мс",
        ["save"] = "Сохранить",
        ["cancel"] = "Отмена",
        ["source.auto"] = "авто",
        ["source.manual"] = "вручную",
        ["untitled"] = "Без названия",
        ["tip.rename"] = "Нажмите на название, чтобы переименовать",
        ["card.launch"] = "Запустить",
        ["card.stop"] = "Остановить",
        ["tip.on"] = "English включён",
        ["tip.off"] = "English выключен",
        ["tray.tooltip"] = "LayoutGuard — раскладка в играх",
        ["tray.on"] = "Работает — выключить",
        ["tray.off"] = "Выключено — включить",
        ["tray.add"] = "Добавить текущее окно как игру…",
        ["tray.games"] = "Игры ({0})",
        ["tray.empty"] = "список пуст",
        ["tray.settings"] = "Настройки…",
        ["tray.exit"] = "Выход",
        ["tray.tip.on"] = "English включён — нажмите, чтобы отключить",
        ["tray.tip.off"] = "English выключен — нажмите, чтобы включить",
        ["tray.added"] = "Игра добавлена: {0}",
        ["tray.noWindow"] = "Не удалось определить активное окно.",
        ["tray.switchFirst"] = "Сначала переключитесь в окно игры, а затем выберите этот пункт.",
        ["tray.exists"] = "«{0}» уже есть в списке игр.",
        ["dlg.fileTitle"] = "Выберите запускаемый файл игры",
        ["dlg.add.title"] = "Новая игра",
        ["dlg.add.lead"] = "Укажите процесс или выберите exe. Название окна можно оставить пустым.",
        ["dlg.name"] = "Название",
        ["dlg.name.ph"] = "Например, The Witcher 3",
        ["dlg.process"] = "Имя процесса",
        ["dlg.process.ph"] = "Например, witcher3",
        ["dlg.title"] = "Заголовок окна содержит",
        ["dlg.title.ph"] = "Необязательно",
        ["dlg.pick"] = "Из запущенных…",
        ["dlg.exe"] = "Указать .exe…",
        ["dlg.add"] = "Добавить",
        ["dlg.need"] = "Укажите имя процесса или заголовок окна.",
        ["dlg.dup"] = "Такая игра уже есть в списке.",
        ["dlg.exeFilter"] = "Программы (*.exe)|*.exe|Все файлы (*.*)|*.*",
        ["pick.title"] = "Запущенные окна",
        ["pick.lead"] = "Выберите окно, в котором нужно держать английскую раскладку.",
        ["pick.choose"] = "Выбрать",
        ["pick.empty"] = "Подходящих окон нет. Запустите игру и откройте этот список снова.",
        ["already"] = "LayoutGuard уже запущен.",
        ["status.off"] = "выключено",
        ["status.noWindow"] = "нет активного окна",
        ["status.settings"] = "окно настроек",
        ["status.game"] = "игра {0} → English",
        ["status.gameBack"] = "игра {0} → возврат на English",
        ["status.window"] = "обычное окно: {0}",
        ["status.noEnglish"] = "English-раскладка не найдена",
        ["section.update"] = "Обновления",
        ["update.row"] = "Версия {0}",
        ["update.row.desc"] = "Новые версии приходят из релизов GitHub.",
        ["update.row.ready"] = "Доступна версия {0}. Можно поставить её сейчас.",
        ["update.row.scheduled"] = "Версия {0} встанет при следующем запуске.",
        ["update.row.fail"] = "Не удалось заменить файл программы. Откройте обновление ещё раз.",
        ["update.check"] = "Проверить",
        ["update.open"] = "Открыть",
        ["tray.update"] = "Обновление {0}…",
        ["tray.check"] = "Проверить обновления",
        ["tray.updateReady"] = "Доступно обновление {0}",
        ["update.kicker"] = "Релиз",
        ["update.title"] = "Доступно обновление",
        ["update.lead"] = "Новая версия лежит в релизах GitHub. Её можно поставить сразу или оставить до следующего запуска.",
        ["update.now"] = "Сейчас",
        ["update.next"] = "Новая",
        ["update.installed"] = "Установлена",
        ["update.notes"] = "Что нового",
        ["update.noNotes"] = "В этом релизе нет описания.",
        ["update.download"] = "Загрузить сейчас",
        ["update.downloaded"] = "Уже загружено",
        ["update.restart"] = "Обновить и перезапустить",
        ["update.nextLaunch"] = "Обновить при следующем запуске",
        ["update.scheduledButton"] = "Встанет при следующем запуске",
        ["update.notNow"] = "Не сейчас",
        ["update.close"] = "Закрыть",
        ["update.checkingTitle"] = "Проверяем обновления",
        ["update.checking"] = "Смотрим последний релиз на GitHub…",
        ["update.downloading"] = "Загрузка {0}%",
        ["update.ready"] = "Файл обновления уже на диске.",
        ["update.scheduled"] = "Обновление применится при следующем запуске.",
        ["update.restarting"] = "Сохраняем настройки и перезапускаем…",
        ["update.current.title"] = "У вас последняя версия",
        ["update.current.lead"] = "LayoutGuard {0}. Более новой версии на GitHub нет.",
        ["update.none.title"] = "Релизов пока нет",
        ["update.none.lead"] = "Когда на GitHub появится версия новее, чем {0}, она покажется здесь.",
        ["update.failedTitle"] = "GitHub сейчас недоступен",
        ["update.failed"] = "Проверьте сеть и попробуйте ещё раз.",
        ["update.noAsset"] = "В последнем релизе нет установщика и портативной сборки.",
        ["update.badfile"] = "Файл обновления не прошёл проверку и был отклонён.",
        ["update.replaceFailed"] = "Не удалось заменить запущенный файл. Держите программу в папке, куда можно записывать.",
        ["update.retry"] = "Попробовать снова"
    };

    private static Dictionary<string, string> En() => new()
    {
        ["brand.tag"] = "layout, kept in place",
        ["nav.games"] = "Games",
        ["nav.settings"] = "Settings",
        ["status.on"] = "Protection on",
        ["status.off"] = "Protection off",
        ["status.on.sub"] = "English inside games",
        ["status.off.sub"] = "layout stays as it is",
        ["games.title"] = "Games",
        ["games.lead"] = "LayoutGuard keeps the English layout in these windows.",
        ["games.search"] = "Search games…",
        ["games.add"] = "Add game",
        ["games.scanning"] = "looking for installed games…",
        ["games.scanning.more"] = "Checking Steam, Epic, GOG, Xbox and Ubisoft.",
        ["games.none"] = "nothing here yet",
        ["games.covers"] = "loading covers…",
        ["games.header.scanning"] = "Looking for installed games…",
        ["games.header.more"] = "{0}  ·  still looking…",
        ["games.header.empty"] = "No games yet",
        ["games.header.covers"] = "{0}  ·  English on for {1}  ·  loading covers",
        ["games.header.ready"] = "{0}  ·  English on for {1}",
        ["games.empty.scanning"] = "Looking through Steam, Epic, GOG,\nUbisoft, EA, Battle.net, Riot, Rockstar and Xbox.",
        ["games.empty.none"] = "No installed games found.\n\nThey are picked up from launchers on their own.\nOr press “Add game”.",
        ["games.empty.filter"] = "Nothing found.\nTry a different search.",
        ["settings.title"] = "Settings",
        ["settings.lead"] = "How LayoutGuard behaves in games, at Windows startup, and on this screen.",
        ["section.protect"] = "In games",
        ["opt.protect"] = "Keep the English layout",
        ["opt.protect.desc"] = "The main switch. While it is off, the layout is left alone.",
        ["opt.detect"] = "Detect games automatically",
        ["opt.detect.desc"] = "Fullscreen and borderless windows are added to the list on their own.",
        ["opt.fallback"] = "Alt + Shift fallback",
        ["opt.fallback.desc"] = "If a game ignores the layout change, send the Windows shortcut.",
        ["section.start"] = "Startup",
        ["opt.open"] = "Open the window on start",
        ["opt.open.desc"] = "Turn this off and Layout Guard stays in the tray.",
        ["opt.defaultEn"] = "English as the default",
        ["opt.defaultEn.desc"] = "Once, when Windows starts, make English the first layout.",
        ["opt.startup"] = "Start with Windows",
        ["opt.startup.desc"] = "The program sits in the tray after you sign in.",
        ["section.look"] = "Interface",
        ["opt.language"] = "Language",
        ["opt.language.desc"] = "Russian, English or Ukrainian. Changes right away.",
        ["opt.monitors"] = "Layout mark on every monitor",
        ["opt.monitors.desc"] = "A violet mark with the current keyboard layout beside the clock on each monitor's taskbar.",
        ["section.check"] = "Checking",
        ["opt.poll"] = "How often to check the window",
        ["opt.poll.desc"] = "50 to 2000 ms. Lower reacts faster and uses a little more CPU.",
        ["opt.poll.unit"] = "ms",
        ["save"] = "Save",
        ["cancel"] = "Cancel",
        ["source.auto"] = "auto",
        ["source.manual"] = "manual",
        ["untitled"] = "Untitled",
        ["tip.rename"] = "Click the name to rename",
        ["card.launch"] = "Launch",
        ["card.stop"] = "Stop",
        ["tip.on"] = "English is on",
        ["tip.off"] = "English is off",
        ["tray.tooltip"] = "LayoutGuard — layout in games",
        ["tray.on"] = "On — turn off",
        ["tray.off"] = "Off — turn on",
        ["tray.add"] = "Add the current window as a game…",
        ["tray.games"] = "Games ({0})",
        ["tray.empty"] = "the list is empty",
        ["tray.settings"] = "Settings…",
        ["tray.exit"] = "Exit",
        ["tray.tip.on"] = "English is on — click to turn it off",
        ["tray.tip.off"] = "English is off — click to turn it on",
        ["tray.added"] = "Game added: {0}",
        ["tray.noWindow"] = "Could not tell which window is active.",
        ["tray.switchFirst"] = "Switch to the game window first, then choose this item.",
        ["tray.exists"] = "“{0}” is already in the game list.",
        ["dlg.fileTitle"] = "Choose the game executable",
        ["dlg.add.title"] = "New game",
        ["dlg.add.lead"] = "Enter a process name or pick an exe. The window title can stay empty.",
        ["dlg.name"] = "Name",
        ["dlg.name.ph"] = "For example, The Witcher 3",
        ["dlg.process"] = "Process name",
        ["dlg.process.ph"] = "For example, witcher3",
        ["dlg.title"] = "Window title contains",
        ["dlg.title.ph"] = "Optional",
        ["dlg.pick"] = "Running…",
        ["dlg.exe"] = "Browse .exe…",
        ["dlg.add"] = "Add",
        ["dlg.need"] = "Enter a process name or a window title.",
        ["dlg.dup"] = "That game is already in the list.",
        ["dlg.exeFilter"] = "Programs (*.exe)|*.exe|All files (*.*)|*.*",
        ["pick.title"] = "Running windows",
        ["pick.lead"] = "Choose the window that should stay on the English layout.",
        ["pick.choose"] = "Choose",
        ["pick.empty"] = "No suitable windows. Start the game and open this list again.",
        ["already"] = "LayoutGuard is already running.",
        ["status.off"] = "off",
        ["status.noWindow"] = "no active window",
        ["status.settings"] = "settings window",
        ["status.game"] = "game {0} → English",
        ["status.gameBack"] = "game {0} → back to English",
        ["status.window"] = "regular window: {0}",
        ["status.noEnglish"] = "English layout was not found",
        ["section.update"] = "Updates",
        ["update.row"] = "Version {0}",
        ["update.row.desc"] = "New versions come from GitHub releases.",
        ["update.row.ready"] = "Version {0} is ready to install.",
        ["update.row.scheduled"] = "Version {0} will be installed the next time LayoutGuard starts.",
        ["update.row.fail"] = "The program file could not be replaced. Open the update and try again.",
        ["update.check"] = "Check",
        ["update.open"] = "Open",
        ["tray.update"] = "Update {0}…",
        ["tray.check"] = "Check for updates",
        ["tray.updateReady"] = "Update {0} is available",
        ["update.kicker"] = "Release",
        ["update.title"] = "An update is available",
        ["update.lead"] = "A newer version is on GitHub. Install it now, or keep it until the next launch.",
        ["update.now"] = "Installed",
        ["update.next"] = "New",
        ["update.installed"] = "This copy",
        ["update.notes"] = "What's new",
        ["update.noNotes"] = "This release has no notes.",
        ["update.download"] = "Download now",
        ["update.downloaded"] = "Downloaded",
        ["update.restart"] = "Update and restart",
        ["update.nextLaunch"] = "Update on next launch",
        ["update.scheduledButton"] = "Will update on next launch",
        ["update.notNow"] = "Not now",
        ["update.close"] = "Close",
        ["update.checkingTitle"] = "Checking for updates",
        ["update.checking"] = "Looking at the latest GitHub release…",
        ["update.downloading"] = "Downloading {0}%",
        ["update.ready"] = "The update is already on disk.",
        ["update.scheduled"] = "The update will be installed the next time LayoutGuard starts.",
        ["update.restarting"] = "Saving and restarting…",
        ["update.current.title"] = "You have the latest version",
        ["update.current.lead"] = "LayoutGuard {0}. Nothing newer is on GitHub.",
        ["update.none.title"] = "No releases yet",
        ["update.none.lead"] = "When GitHub has a version newer than {0}, it will show up here.",
        ["update.failedTitle"] = "GitHub could not be reached",
        ["update.failed"] = "Check the connection and try again.",
        ["update.noAsset"] = "The latest release has neither an installer nor a portable build.",
        ["update.badfile"] = "The downloaded file did not match the release and was discarded.",
        ["update.replaceFailed"] = "The running program could not be replaced. Keep LayoutGuard in a folder you can write to.",
        ["update.retry"] = "Try again"
    };

    private static Dictionary<string, string> Uk() => new()
    {
        ["brand.tag"] = "розкладка під контролем",
        ["nav.games"] = "Ігри",
        ["nav.settings"] = "Налаштування",
        ["status.on"] = "Захист увімкнено",
        ["status.off"] = "Захист вимкнено",
        ["status.on.sub"] = "English в іграх",
        ["status.off.sub"] = "розкладка не змінюється",
        ["games.title"] = "Ігри",
        ["games.lead"] = "У цих вікнах LayoutGuard тримає англійську розкладку.",
        ["games.search"] = "Пошук гри…",
        ["games.add"] = "Додати гру",
        ["games.scanning"] = "шукаємо встановлені ігри…",
        ["games.scanning.more"] = "Шукаємо ігри в Steam, Epic, GOG, Xbox і Ubisoft.",
        ["games.none"] = "поки порожньо",
        ["games.covers"] = "завантажуємо обкладинки…",
        ["games.header.scanning"] = "Шукаємо встановлені ігри…",
        ["games.header.more"] = "{0}  ·  шукаємо ще…",
        ["games.header.empty"] = "Поки немає ігор",
        ["games.header.covers"] = "{0}  ·  English увімкнено для {1}  ·  завантажуємо обкладинки",
        ["games.header.ready"] = "{0}  ·  English увімкнено для {1}",
        ["games.empty.scanning"] = "Шукаємо встановлені ігри в Steam, Epic, GOG,\nUbisoft, EA, Battle.net, Riot, Rockstar і Xbox.",
        ["games.empty.none"] = "Встановлених ігор не знайдено.\n\nВони підтягуються з лаунчерів самі.\nАбо натисніть «Додати гру».",
        ["games.empty.filter"] = "Нічого не знайдено.\nСпробуйте змінити запит.",
        ["settings.title"] = "Налаштування",
        ["settings.lead"] = "Як програма поводиться в іграх, під час запуску Windows і на цьому екрані.",
        ["section.protect"] = "В іграх",
        ["opt.protect"] = "Тримати англійську розкладку",
        ["opt.protect.desc"] = "Головний вимикач. Поки він вимкнений, розкладка не змінюється.",
        ["opt.detect"] = "Знаходити ігри автоматично",
        ["opt.detect.desc"] = "Повноекранні та безрамкові вікна самі потрапляють до списку.",
        ["opt.fallback"] = "Запасний Alt + Shift",
        ["opt.fallback.desc"] = "Якщо гра не прийняла зміну розкладки, надіслати перемикання Windows.",
        ["section.start"] = "Запуск",
        ["opt.open"] = "Відкривати вікно під час запуску",
        ["opt.open.desc"] = "Вимкніть, щоб програма одразу лишалася в треї.",
        ["opt.defaultEn"] = "Англійська за замовчуванням",
        ["opt.defaultEn.desc"] = "Один раз на старті Windows зробити English першою розкладкою.",
        ["opt.startup"] = "Запускати разом із Windows",
        ["opt.startup.desc"] = "Програма буде в треї після входу в систему.",
        ["section.look"] = "Інтерфейс",
        ["opt.language"] = "Мова",
        ["opt.language.desc"] = "Російська, English або українська. Змінюється одразу.",
        ["opt.monitors"] = "Мітка розкладки на всіх моніторах",
        ["opt.monitors.desc"] = "Фіолетова мітка з поточною розкладкою біля годинника на панелі завдань кожного монітора.",
        ["section.check"] = "Перевірка",
        ["opt.poll"] = "Як часто перевіряти вікно",
        ["opt.poll.desc"] = "Від 50 до 2000 мс. Менше — швидша реакція, трохи більше навантаження.",
        ["opt.poll.unit"] = "мс",
        ["save"] = "Зберегти",
        ["cancel"] = "Скасувати",
        ["source.auto"] = "авто",
        ["source.manual"] = "вручну",
        ["untitled"] = "Без назви",
        ["tip.rename"] = "Натисніть на назву, щоб перейменувати",
        ["card.launch"] = "Запустити",
        ["card.stop"] = "Зупинити",
        ["tip.on"] = "English увімкнено",
        ["tip.off"] = "English вимкнено",
        ["tray.tooltip"] = "LayoutGuard — розкладка в іграх",
        ["tray.on"] = "Працює — вимкнути",
        ["tray.off"] = "Вимкнено — увімкнути",
        ["tray.add"] = "Додати поточне вікно як гру…",
        ["tray.games"] = "Ігри ({0})",
        ["tray.empty"] = "список порожній",
        ["tray.settings"] = "Налаштування…",
        ["tray.exit"] = "Вихід",
        ["tray.tip.on"] = "English увімкнено — натисніть, щоб вимкнути",
        ["tray.tip.off"] = "English вимкнено — натисніть, щоб увімкнути",
        ["tray.added"] = "Гру додано: {0}",
        ["tray.noWindow"] = "Не вдалося визначити активне вікно.",
        ["tray.switchFirst"] = "Спочатку перейдіть до вікна гри, а потім виберіть цей пункт.",
        ["tray.exists"] = "«{0}» уже є в списку ігор.",
        ["dlg.fileTitle"] = "Виберіть виконуваний файл гри",
        ["dlg.add.title"] = "Нова гра",
        ["dlg.add.lead"] = "Вкажіть процес або виберіть exe. Назву вікна можна залишити порожньою.",
        ["dlg.name"] = "Назва",
        ["dlg.name.ph"] = "Наприклад, The Witcher 3",
        ["dlg.process"] = "Ім’я процесу",
        ["dlg.process.ph"] = "Наприклад, witcher3",
        ["dlg.title"] = "Заголовок вікна містить",
        ["dlg.title.ph"] = "Необов’язково",
        ["dlg.pick"] = "Із запущених…",
        ["dlg.exe"] = "Вказати .exe…",
        ["dlg.add"] = "Додати",
        ["dlg.need"] = "Вкажіть ім’я процесу або заголовок вікна.",
        ["dlg.dup"] = "Така гра вже є в списку.",
        ["dlg.exeFilter"] = "Програми (*.exe)|*.exe|Усі файли (*.*)|*.*",
        ["pick.title"] = "Запущені вікна",
        ["pick.lead"] = "Виберіть вікно, у якому треба тримати англійську розкладку.",
        ["pick.choose"] = "Вибрати",
        ["pick.empty"] = "Підхожих вікон немає. Запустіть гру і відкрийте цей список знову.",
        ["already"] = "LayoutGuard уже запущено.",
        ["status.off"] = "вимкнено",
        ["status.noWindow"] = "немає активного вікна",
        ["status.settings"] = "вікно налаштувань",
        ["status.game"] = "гра {0} → English",
        ["status.gameBack"] = "гра {0} → повернення на English",
        ["status.window"] = "звичайне вікно: {0}",
        ["status.noEnglish"] = "English-розкладку не знайдено",
        ["section.update"] = "Оновлення",
        ["update.row"] = "Версія {0}",
        ["update.row.desc"] = "Нові версії надходять із релізів GitHub.",
        ["update.row.ready"] = "Доступна версія {0}. Її можна поставити зараз.",
        ["update.row.scheduled"] = "Версія {0} стане під час наступного запуску.",
        ["update.row.fail"] = "Не вдалося замінити файл програми. Відкрийте оновлення ще раз.",
        ["update.check"] = "Перевірити",
        ["update.open"] = "Відкрити",
        ["tray.update"] = "Оновлення {0}…",
        ["tray.check"] = "Перевірити оновлення",
        ["tray.updateReady"] = "Доступне оновлення {0}",
        ["update.kicker"] = "Реліз",
        ["update.title"] = "Доступне оновлення",
        ["update.lead"] = "Нова версія лежить у релізах GitHub. Її можна поставити одразу або залишити до наступного запуску.",
        ["update.now"] = "Зараз",
        ["update.next"] = "Нова",
        ["update.installed"] = "Встановлена",
        ["update.notes"] = "Що нового",
        ["update.noNotes"] = "У цьому релізі немає опису.",
        ["update.download"] = "Завантажити зараз",
        ["update.downloaded"] = "Уже завантажено",
        ["update.restart"] = "Оновити і перезапустити",
        ["update.nextLaunch"] = "Оновити під час наступного запуску",
        ["update.scheduledButton"] = "Стане під час наступного запуску",
        ["update.notNow"] = "Не зараз",
        ["update.close"] = "Закрити",
        ["update.checkingTitle"] = "Перевіряємо оновлення",
        ["update.checking"] = "Дивимось останній реліз на GitHub…",
        ["update.downloading"] = "Завантаження {0}%",
        ["update.ready"] = "Файл оновлення вже на диску.",
        ["update.scheduled"] = "Оновлення застосується під час наступного запуску.",
        ["update.restarting"] = "Зберігаємо налаштування і перезапускаємо…",
        ["update.current.title"] = "У вас остання версія",
        ["update.current.lead"] = "LayoutGuard {0}. Новішої версії на GitHub немає.",
        ["update.none.title"] = "Релізів поки немає",
        ["update.none.lead"] = "Коли на GitHub з’явиться версія новіша за {0}, вона покажеться тут.",
        ["update.failedTitle"] = "GitHub зараз недоступний",
        ["update.failed"] = "Перевірте мережу і спробуйте ще раз.",
        ["update.noAsset"] = "В останньому релізі немає ні інсталятора, ні портативної збірки.",
        ["update.badfile"] = "Файл оновлення не пройшов перевірку і був відхилений.",
        ["update.replaceFailed"] = "Не вдалося замінити запущений файл. Тримайте програму в папці, куди можна записувати.",
        ["update.retry"] = "Спробувати знову"
    };
}
