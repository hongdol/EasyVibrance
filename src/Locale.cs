using System;
using System.Collections.Generic;
using System.Globalization;

namespace EasyVibrance
{
    internal static class Locale
    {
        internal static readonly string[] Codes = { "ko", "en", "ja", "ru" };
        internal static readonly string[] Names = { "한국어", "English", "日本語", "Русский" };
        static readonly string[] Cultures = { "ko-KR", "en-US", "ja-JP", "ru-RU" };
        static int index;
        internal static CultureInfo Culture => CultureInfo.GetCultureInfo(Cultures[index]);
        internal static string NativeName => Names[index];
        internal static IEnumerable<string> ResourceKeys => translations.Keys;

        internal static string Normalize(string code)
        {
            int i = Array.FindIndex(Codes, x => String.Equals(x, code, StringComparison.OrdinalIgnoreCase));
            return Codes[Math.Max(0, i)];
        }

        internal static void Select(string code)
        {
            index = Array.IndexOf(Codes, Normalize(code));
        }

        internal static string T(string key) => translations[key][index];
        internal static string ForLanguage(string key, int language) => translations[key][language];
        internal static string T(string key, object value) => String.Format(Culture, T(key), value);

        // Columns follow Codes. Keep complete sentences together so word order can vary.
        static readonly Dictionary<string, string[]> translations = new Dictionary<string, string[]>
        {
            { "Language", new[] { "표시 언어", "Display language", "表示言語", "Язык интерфейса" } },
            { "LanguageHelp", new[] { "저장하면 바로 적용되며 다음 실행에도 유지됩니다.", "Changes take effect when you save and are kept when you reopen the app.", "保存するとすぐに反映され、次回の起動時にも同じ言語で表示されます。", "Язык изменится после сохранения и останется выбранным при следующем запуске." } },
            { "AutoApply", new[] { "게임별 자동 적용", "Auto-apply per game", "ゲームごとに自動適用", "Автоприменение для игр" } },
            { "Settings", new[] { "환경 설정", "Settings", "設定", "Настройки" } },
            { "Minimize", new[] { "최소화", "Minimize", "最小化", "Свернуть" } },
            { "Hide", new[] { "트레이로 숨기기", "Hide in system tray", "タスクトレイに隠す", "Свернуть в трей" } },
            { "Games", new[] { "게임", "Games", "ゲーム", "Игры" } },
            { "EditGame", new[] { "게임 편집", "Edit game", "ゲームを編集", "Изменить игру" } },
            { "RemoveGame", new[] { "게임 삭제", "Remove game", "ゲームを削除", "Удалить игру" } },
            { "AddGame", new[] { "게임 추가", "Add game", "ゲームを追加", "Добавить игру" } },
            { "AddGameButton", new[] { "＋  게임 추가", "＋  Add game", "＋  ゲームを追加", "＋  Добавить игру" } },
            { "Icon", new[] { "아이콘", "Icon", "アイコン", "Значок" } },
            { "GameName", new[] { "게임 이름", "Game name", "ゲーム名", "Название игры" } },
            { "Process", new[] { "프로세스 이름", "Process name", "プロセス名", "Имя процесса" } },
            { "GameList", new[] { "게임 목록", "Game list", "ゲーム一覧", "Список игр" } },
            { "Presets", new[] { "프리셋", "Presets", "プリセット", "Пресеты" } },
            { "RenamePreset", new[] { "프리셋 이름 변경", "Rename preset", "プリセット名を変更", "Переименовать пресет" } },
            { "RemovePreset", new[] { "프리셋 삭제", "Delete preset", "プリセットを削除", "Удалить пресет" } },
            { "DuplicateButton", new[] { "＋  복제", "＋  Duplicate", "＋  複製", "＋  Создать копию" } },
            { "PresetList", new[] { "프리셋 목록", "Preset list", "プリセット一覧", "Список пресетов" } },
            { "Import", new[] { "가져오기", "Import", "インポート", "Импорт" } },
            { "Export", new[] { "내보내기", "Export", "エクスポート", "Экспорт" } },
            { "Bind", new[] { "단축키 지정", "Set shortcut", "ショートカットを設定", "Назначить сочетание клавиш" } },
            { "Adjust", new[] { "색상 조정", "Color settings", "色の調整", "Настройка цвета" } },
            { "Reset", new[] { "초기화", "Reset", "リセット", "Сбросить" } },
            { "KeysOn", new[] { "게임 중 단축키", "In-game shortcuts", "ゲーム内ショートカット", "Горячие клавиши в игре" } },
            { "AutoSave", new[] { "자동 저장 사용 중", "Autosave on", "自動保存オン", "Автосохранение включено" } },
            { "Close", new[] { "닫기", "Close", "閉じる", "Закрыть" } },
            { "Save", new[] { "저장", "Save", "保存", "Сохранить" } },
            { "Cancel", new[] { "취소", "Cancel", "キャンセル", "Отмена" } },
            { "Delete", new[] { "삭제", "Delete", "削除", "Удалить" } },
            { "TrayStart", new[] { "시작할 때 트레이로 최소화", "Start minimized in the system tray", "起動時にタスクトレイに最小化", "Запускать свёрнутым в трей" } },
            { "TrayHelp", new[] { "창을 닫으면 트레이에서 계속 실행됩니다. 트레이 아이콘을 두 번 클릭하면 다시 열립니다.", "Closing the window keeps the app running. Double-click the tray icon to reopen it.", "ウィンドウを閉じてもアプリは動作を続けます。タスクトレイのアイコンをダブルクリックすると再表示できます。", "После закрытия окна приложение продолжит работать. Чтобы открыть его снова, дважды щёлкните значок в трее." } },
            { "QuitApp", new[] { "앱 종료", "Quit app", "アプリを終了", "Выйти из приложения" } },
            { "OpenApp", new[] { "EasyVibrance 열기", "Open EasyVibrance", "EasyVibrance を開く", "Открыть EasyVibrance" } },
            { "Auto", new[] { "자동 적용", "Auto-apply", "自動適用", "Автоприменение" } },
            { "ByGame", new[] { "게임별 프리셋", "Presets by game", "ゲーム別プリセット", "Пресеты по играм" } },
            { "Quit", new[] { "종료", "Quit", "終了", "Выход" } },
            { "Enabled", new[] { "자동 적용 켜짐", "Auto-apply on", "自動適用オン", "Автоприменение включено" } },
            { "Paused", new[] { "자동 적용 일시 중지", "Auto-apply paused", "自動適用を一時停止中", "Автоприменение приостановлено" } },
            { "ShortcutFailed", new[] { "단축키 등록 실패 · {0}", "Could not register shortcuts · {0}", "ショートカットを登録できませんでした · {0}", "Не удалось зарегистрировать горячие клавиши · {0}" } },
            { "Unsupported", new[] { "선택한 모니터에서 채도를 조절할 수 없습니다. NVIDIA 또는 AMD 드라이버 지원을 확인하세요.", "Saturation is unavailable on this monitor. Check NVIDIA or AMD driver support.", "このモニターでは彩度を調整できません。NVIDIA または AMD ドライバーの対応状況をご確認ください。", "Насыщенность на этом мониторе недоступна. Проверьте поддержку в драйвере NVIDIA или AMD." } },
            { "Monitor", new[] { "모니터 {0}", "Monitor {0}", "モニター {0}", "Монитор {0}" } },
            { "Saving", new[] { "저장 중…", "Saving…", "保存中…", "Сохранение…" } },
            { "Saved", new[] { "변경사항 저장됨", "Changes saved", "変更を保存しました", "Изменения сохранены" } },
            { "SaveFailed", new[] { "저장 실패 · {0}", "Could not save · {0}", "保存できませんでした · {0}", "Ошибка сохранения · {0}" } },
            { "Unsaved", new[] { "저장하지 못한 변경 사항이 있습니다. 종료할까요?", "Some changes could not be saved. Quit anyway?", "保存できなかった変更があります。終了しますか？", "Не удалось сохранить некоторые изменения. Всё равно выйти?" } },
            { "AlreadyRunning", new[] { "이미 실행 중입니다. 트레이에서 EasyVibrance를 열어 주세요.", "EasyVibrance is already running. Open it from the system tray.", "EasyVibrance は起動中です。タスクトレイから開いてください。", "EasyVibrance уже запущен. Откройте его из трея." } },
            { "Brightness", new[] { "밝기", "Brightness", "明るさ", "Яркость" } },
            { "Contrast", new[] { "대비", "Contrast", "コントラスト", "Контрастность" } },
            { "Gamma", new[] { "감마", "Gamma", "ガンマ", "Гамма" } },
            { "Saturation", new[] { "채도", "Saturation", "彩度", "Насыщенность" } },
            { "ResetHint", new[] { "더블클릭으로 초기화", "Double-click to reset", "ダブルクリックでリセット", "Дважды щёлкните для сброса" } },
            { "ValueInput", new[] { "{0} 입력", "{0} input", "{0}の入力", "Ввод значения «{0}»" } },
            { "RangeError", new[] { "입력 범위를 벗어나 이전 값으로 복원했습니다.", "Value out of range. The previous value was restored.", "範囲外のため、元の値に戻しました。", "Значение вне диапазона. Восстановлено предыдущее значение." } },
            { "Unbound", new[] { "미지정", "Unassigned", "未設定", "Не назначено" } },
            { "NoWinKey", new[] { "Windows 키를 뺀 조합을 사용하세요.", "Use a shortcut without the Windows key.", "Windows キーを含まない組み合わせを使用してください。", "Выберите сочетание без клавиши Windows." } },
            { "InvalidShare", new[] { "올바른 EasyVibrance 프리셋 파일이나 코드를 선택하세요.", "Choose a valid EasyVibrance preset file or enter a valid code.", "有効な EasyVibrance プリセットファイルまたはコードを使用してください。", "Выберите корректный файл пресета EasyVibrance или введите действительный код." } },
            { "ImportFailed", new[] { "가져오기 실패", "Import failed", "インポート失敗", "Ошибка импорта" } },
            { "GameSource", new[] { "실행 파일 경로 또는 프로세스 이름", "Executable path or process name", "実行ファイルのパスまたはプロセス名", "Путь к исполняемому файлу или имя процесса" } },
            { "GameHint", new[] { "런처 대신 게임 창을 표시하는 실행 파일을 선택하세요.", "Choose the executable that opens the game window. Avoid selecting the launcher.", "ランチャーではなく、ゲーム画面を表示する実行ファイルを選択してください。", "Выберите исполняемый файл самой игры, а не программы запуска." } },
            { "Browse", new[] { "실행 파일 찾기", "Browse for executable", "実行ファイルを選択", "Выбрать файл игры" } },
            { "Exe", new[] { "실행 파일", "Executable", "実行ファイル", "Исполняемый файл" } },
            { "ConfirmGame", new[] { "‘{0}’ 및 등록된 모든 프리셋을 목록에서 삭제할까요?", "Remove “{0}” and all its presets from the list?", "「{0}」とそのすべてのプリセットを一覧から削除しますか？", "Удалить «{0}» и все пресеты этой игры из списка?" } },
            { "DuplicatePreset", new[] { "프리셋 복제", "Duplicate preset", "プリセットを複製", "Создать копию пресета" } },
            { "Rename", new[] { "이름 변경", "Rename", "名前を変更", "Переименовать" } },
            { "PresetName", new[] { "프리셋 이름", "Preset name", "プリセット名", "Название пресета" } },
            { "CopyName", new[] { "{0} 복사본", "{0} copy", "{0} のコピー", "{0} (копия)" } },
            { "Duplicate", new[] { "복제", "Duplicate", "複製", "Создать копию" } },
            { "ConfirmPreset", new[] { "‘{0}’ 프리셋을 삭제할까요?", "Delete the preset “{0}”?", "プリセット「{0}」を削除しますか？", "Удалить пресет «{0}»?" } },
            { "ResetColors", new[] { "색상 초기화", "Reset colors", "色をリセット", "Сбросить цвета" } },
            { "ConfirmReset", new[] { "‘{0}’의 색상값을 기본값으로 되돌릴까요? 단축키는 유지됩니다.", "Reset colors for “{0}” to their defaults? The shortcut will stay the same.", "「{0}」の色を初期値に戻しますか？ショートカットは維持されます。", "Восстановить исходные цвета пресета «{0}»? Сочетание клавиш сохранится." } },
            { "PressKey", new[] { "‘{0}’에 사용할 키 조합을 누르세요. Esc를 누르면 취소합니다.", "Press a shortcut for “{0}”. Press Esc to cancel.", "「{0}」のキーの組み合わせを押してください。Esc でキャンセルします。", "Нажмите сочетание клавиш для «{0}». Для отмены нажмите Esc." } },
            { "NeedTwo", new[] { "프리셋을 두 개 이상 만들면 게임 중 전환할 수 있습니다.", "Create at least two presets to switch between them in a game.", "プリセットを2つ以上作成すると、ゲーム中に切り替えられます。", "Создайте хотя бы два пресета, чтобы переключаться между ними в игре." } },
            { "Unbind", new[] { "해제", "Clear", "解除", "Снять" } },
            { "KeyUsed", new[] { "Windows 또는 다른 앱이 사용 중인 조합입니다.", "Windows or another app already uses this shortcut.", "Windows または他のアプリがこのショートカットを使用しています。", "Это сочетание уже использует Windows или другое приложение." } },
            { "Reserved", new[] { "예약된 키입니다. 다른 조합을 선택하세요.", "Reserved key. Choose another shortcut.", "予約済みのキーです。別の組み合わせを選択してください。", "Клавиша зарезервирована. Выберите другое сочетание." } },
            { "Target", new[] { "대상 모니터", "Target monitor", "対象モニター", "Выбор монитора" } },
            { "PresetFile", new[] { "EasyVibrance 프리셋", "EasyVibrance preset", "EasyVibrance プリセット", "Пресет EasyVibrance" } },
            { "ExportTitle", new[] { "프리셋 내보내기", "Export presets", "プリセットのエクスポート", "Экспорт пресетов" } },
            { "ExportAll", new[] { "이 게임의 프리셋 전체 ({0}개)", "All presets for this game ({0})", "このゲームのすべてのプリセット（{0}件）", "Все пресеты этой игры ({0})" } },
            { "ShareHint", new[] { "게임과 프리셋 이름, 색상값을 공유합니다. 단축키와 실행 파일 경로는 포함되지 않습니다.", "Shares game and preset names and color values. Shortcuts and file paths stay private.", "ゲーム名、プリセット名、色の設定を共有します。ショートカットや実行ファイルのパスは含まれません。", "Передаются названия игры и пресетов, а также настройки цвета. Сочетания клавиш и пути к файлам остаются у вас." } },
            { "SaveFile", new[] { "파일 저장", "Save file", "ファイルに保存", "Сохранить файл" } },
            { "Extension", new[] { ".evpreset 확장자를 사용하세요.", "Use the .evpreset extension.", "拡張子を .evpreset にしてください。", "Используйте расширение .evpreset." } },
            { "FileSaved", new[] { "프리셋 파일 저장 완료", "Preset file saved", "プリセットファイルを保存しました", "Файл пресета сохранён" } },
            { "CopyCode", new[] { "공유 코드 복사", "Copy share code", "共有コードをコピー", "Скопировать код" } },
            { "LongCode", new[] { "코드가 길어 채팅에서 잘릴 수 있습니다. 파일 저장을 사용하세요.", "Chat may truncate this code. Save a file instead.", "チャットではコードが途中で切れる可能性があります。ファイルに保存してください。", "Чат может обрезать длинный код. Сохраните его в файл." } },
            { "Copied", new[] { "공유 코드 복사 완료 · 채팅에 붙여넣으세요.", "Share code copied. Paste it into chat.", "共有コードをコピーしました。チャットに貼り付けてください。", "Код скопирован. Вставьте его в чат." } },
            { "ImportTitle", new[] { "프리셋 가져오기", "Import presets", "プリセットのインポート", "Импорт пресетов" } },
            { "Paste", new[] { "공유 코드를 붙여넣거나 파일을 선택하세요.", "Paste a share code or choose a file.", "共有コードを貼り付けるか、ファイルを選択してください。", "Вставьте код или выберите файл." } },
            { "Drop", new[] { "창에 .evpreset 파일을 끌어다 놓아도 됩니다.", "You can also drop an .evpreset file onto this window.", "このウィンドウに .evpreset ファイルをドロップすることもできます。", "Можно также перетащить файл .evpreset в это окно." } },
            { "OpenFile", new[] { "파일 열기", "Open file", "ファイルを開く", "Открыть файл" } },
            { "CheckCode", new[] { "코드 확인", "Check code", "コードを確認", "Проверить код" } },
            { "Preview", new[] { "프리셋 미리보기", "Preset preview", "プリセットのプレビュー", "Просмотр пресетов" } },
            { "SourceGame", new[] { "공유한 게임 · {0}", "Source game · {0}", "共有元のゲーム · {0}", "Исходная игра · {0}" } },
            { "ImportHint", new[] { "동일한 이름은 번호를 붙여 추가합니다. 단축키는 가져온 뒤 지정하세요.", "Duplicate names get a number. Set shortcuts after importing.", "同じ名前には番号が付きます。ショートカットはインポート後に設定してください。", "К совпадающим названиям добавится номер. Назначьте сочетания клавиш после импорта." } },
            { "ImportCount", new[] { "{0}개 가져오기", "Import ({0})", "{0}件をインポート", "Импортировать ({0})" } },
            { "ChooseGame", new[] { "게임을 선택하세요.", "Select a game.", "ゲームを選択してください。", "Выберите игру." } },
            { "TargetGame", new[] { "가져올 게임", "Destination game", "インポート先のゲーム", "Игра для импорта" } },
            { "Format", new[] { "지원하지 않는 형식입니다. 한 번에 1~64개를 공유할 수 있습니다.", "Unsupported format. Share 1–64 presets at a time.", "未対応の形式です。一度に共有できるのは1～64件です。", "Неподдерживаемый формат. Можно передать от 1 до 64 пресетов за раз." } },
            { "InvalidColor", new[] { "프리셋 이름 또는 색상값이 잘못되었습니다.", "Invalid preset name or color values.", "プリセット名または色の値が正しくありません。", "Неверное название пресета или значения цвета." } },
            { "TooLarge", new[] { "64KB를 초과했습니다.", "Size exceeds 64 KB.", "64 KB を超えています。", "Размер превышает 64 КБ." } },
            { "Empty", new[] { "프리셋이 비어 있습니다.", "The preset is empty.", "プリセットが空です。", "Пресет пуст." } },
            { "CodePrefix", new[] { "EV1. 으로 시작하는 공유 코드를 확인하세요.", "Check that the share code starts with EV1.", "共有コードが「EV1.」で始まることを確認してください。", "Код должен начинаться с «EV1.»." } },
            { "Default", new[] { "기본", "Default", "標準", "По умолчанию" } },
            { "BadProcess", new[] { "실행 파일 또는 프로세스 이름을 확인하세요.", "Check the executable or process name.", "実行ファイルまたはプロセス名を確認してください。", "Проверьте имя процесса или исполняемого файла." } },
            { "BadKey", new[] { "다른 키 조합을 선택하세요.", "Choose a different shortcut.", "別のキーの組み合わせを選択してください。", "Выберите другое сочетание клавиш." } },
            { "DuplicateKey", new[] { "이 게임의 다른 프리셋에서 사용 중인 단축키입니다.", "Another preset in this game already uses this shortcut.", "このゲームの別のプリセットで使用中のショートカットです。", "Это сочетание уже назначено другому пресету этой игры." } },
            { "BadName", new[] { "비어 있거나 중복된 이름입니다.", "Enter a unique, non-empty name.", "空欄または重複した名前は使えません。", "Введите непустое уникальное название." } },
            { "BadPresets", new[] { "프리셋 목록을 읽을 수 없습니다.", "Cannot read the preset list.", "プリセット一覧を読み込めません。", "Не удалось прочитать список пресетов." } },
            { "BadValues", new[] { "프리셋 값이 유효하지 않습니다.", "Invalid preset values.", "プリセットの値が無効です。", "Недопустимые значения пресета." } },
            { "ProcessUsed", new[] { "이미 등록된 프로세스입니다.", "This process is already registered.", "このプロセスは登録済みです。", "Этот процесс уже добавлен." } },
            { "BadPath", new[] { "실행 파일 경로를 확인하세요.", "Check the executable path.", "実行ファイルのパスを確認してください。", "Проверьте путь к исполняемому файлу." } },
            { "BadGames", new[] { "게임 목록을 확인하세요.", "Check the game list.", "ゲーム一覧を確認してください。", "Проверьте список игр." } },
            { "DuplicateProcess", new[] { "프로세스 이름이 중복됩니다.", "Duplicate process names.", "プロセス名が重複しています。", "Имена процессов повторяются." } },
            { "RecoverySave", new[] { "화면 복구 기록을 저장할 수 없습니다. 저장 공간과 파일 권한을 확인하세요.", "Cannot save the display recovery record. Check disk space and file permissions.", "画面の復元記録を保存できません。空き容量とファイル権限を確認してください。", "Не удалось сохранить данные восстановления экрана. Проверьте свободное место и права доступа." } },
            { "RecoveryGuard", new[] { "복구 프로세스가 준비되지 않아 색상 적용을 중지했습니다.", "Color changes stopped because the recovery process is unavailable.", "復元プロセスが起動できないため、色の適用を停止しました。", "Изменение цвета приостановлено. Процесс восстановления недоступен." } },
            { "RecoveryInvalid", new[] { "복구 기록을 읽을 수 없어 화면 설정 변경을 중지했습니다.", "Display changes are blocked because the recovery record could not be read.", "復元記録を読み込めないため、画面設定の変更を停止しました。", "Изменение настроек экрана заблокировано. Не удалось прочитать данные восстановления." } },
            { "ReadGamma", new[] { "원래 감마를 읽지 못해 감마 조정을 건너뛰었습니다.", "Could not read the original gamma. Gamma adjustment was skipped.", "元のガンマ値を取得できなかったため、調整をスキップしました。", "Не удалось прочитать исходную гамму. Коррекция пропущена." } },
            { "AmdRejected", new[] { "AMD 드라이버가 채도 적용을 거부했습니다.", "The AMD driver rejected the saturation setting.", "AMD ドライバーが彩度の設定を拒否しました。", "Драйвер AMD отклонил настройку насыщенности." } },
            { "SaturationFailed", new[] { "이 모니터에서 채도를 적용할 수 없습니다.", "Cannot apply saturation on this monitor.", "このモニターには彩度を適用できません。", "Не удалось изменить насыщенность на этом мониторе." } },
            { "GammaFailed", new[] { "Windows가 감마 적용을 거부했습니다. 모니터와 HDR 설정을 확인하세요.", "Windows rejected the gamma setting. Check your monitor and HDR settings.", "Windows がガンマ設定を拒否しました。モニターと HDR の設定を確認してください。", "Windows отклонила настройку гаммы. Проверьте настройки монитора и HDR." } },
            { "RestoreGamma", new[] { "감마 복원에 실패했습니다.", "Could not restore gamma.", "ガンマを復元できませんでした。", "Не удалось восстановить гамму." } },
            { "RestoreAmd", new[] { "AMD 채도 복원에 실패했습니다.", "Could not restore AMD saturation.", "AMD の彩度を復元できませんでした。", "Не удалось восстановить насыщенность AMD." } },
            { "RestoreSaturation", new[] { "채도 복원에 실패했습니다.", "Could not restore saturation.", "彩度を復元できませんでした。", "Не удалось восстановить насыщенность." } },
            { "Github", new[] { "GitHub · hongdol", "GitHub · hongdol", "GitHub · hongdol", "GitHub · hongdol" } },
            { "Identify", new[] { "화면 식별", "Identify", "識別", "Определить" } },
            { "BadPlan", new[] { "모니터 설정을 확인하세요.", "Check the monitor configuration.", "モニター設定を確認してください。", "Проверьте настройки мониторов." } },
            { "Primary", new[] { "주 모니터", "Primary", "メイン", "Основной" } },
            { "AllScreens", new[] { "모두", "All monitors", "すべて", "Все мониторы" } },
            { "PickScreens", new[] { "직접 선택", "Select monitors", "個別に選択", "Выбрать" } },
            { "ScreenCount", new[] { "모니터 {0}개", "Monitors ({0})", "モニター {0} 台", "Мониторы ({0})" } },
            { "AllCount", new[] { "전체 모니터 ({0})", "All monitors ({0})", "すべてのモニター ({0})", "Все мониторы ({0})" } },
            { "Offline", new[] { "연결 안 됨", "Disconnected", "未接続", "Нет подключения" } },
            { "MissingCount", new[] { "연결 안 된 모니터 {0}개", "Disconnected monitors ({0})", "未接続のモニター {0} 台", "Отключено мониторов ({0})" } },
            { "NoSaturation", new[] { "채도 미지원", "No saturation control", "彩度非対応", "Регулировка насыщенности недоступна" } },
            { "OwnColors", new[] { "현재 프리셋 색상", "This preset’s colors", "このプリセットの色", "Цвета этого пресета" } },
            { "SelectOne", new[] { "모니터를 하나 이상 선택하세요.", "Select at least one monitor.", "モニターを1台以上選択してください。", "Выберите хотя бы один монитор." } },
            { "PlanHint", new[] { "이 설정은 현재 프리셋에 저장됩니다. 화면마다 다른 프리셋의 색상만 가져올 수 있습니다. ‘모두’는 나중에 연결하는 화면도 포함합니다.", "Saved with this preset. Each monitor can use the colors of another preset. “All monitors” includes displays connected later.", "設定はこのプリセットに保存されます。画面ごとに別のプリセットの色だけを使えます。「すべて」には後で接続する画面も含まれます。", "Настройки сохраняются в этом пресете. Для каждого экрана можно взять цвета другого пресета. Режим «Все мониторы» включает и те экраны, которые вы подключите позже." } },
            { "RemoveSource", new[] { "이 색상을 사용하는 다른 프리셋은 각자 저장된 색상으로 돌아갑니다.", "Other presets using these colors will revert to their own colors.", "この色を使う他のプリセットはそれぞれの色に戻ります。", "Другие пресеты, использующие эти цвета, вернутся к своим цветам." } },
            { "DisplaysChanged", new[] { "모니터 구성이 바뀌었습니다. 모니터 선택을 다시 열어 주세요.", "The display configuration changed. Reopen the monitor selector.", "画面構成が変わりました。モニター選択を開き直してください。", "Конфигурация экранов изменилась. Откройте выбор мониторов ещё раз." } },
            { "LocalMonitors", new[] { "모니터 배치와 화면별 지정은 이 PC에만 저장됩니다. 각 프리셋 자체의 색상만 내보냅니다.", "Monitor assignments stay on this PC. Each preset exports only its own colors.", "モニター割り当てはこの PC にのみ保存されます。各プリセット自体の色だけを書き出します。", "Назначения мониторов остаются на этом компьютере. Каждый пресет передаёт только собственные цвета." } },
            { "Chzzk", new[] { "치지직 · 홍돌 방송", "CHZZK · Hongdol live", "CHZZK · Hongdol の配信", "CHZZK · Трансляции Hongdol" } },
            { "Youtube", new[] { "YouTube · 홍돌", "YouTube · Hongdol", "YouTube · Hongdol", "YouTube · Hongdol" } },
            { "Discord", new[] { "Discord 서버 참여", "Join the Discord server", "Discord サーバーに参加", "Присоединиться к серверу Discord" } },
            { "LinkFailed", new[] { "기본 브라우저에서 링크를 열지 못했습니다.", "Could not open the link in the default browser.", "既定のブラウザーでリンクを開けませんでした。", "Не удалось открыть ссылку в браузере по умолчанию." } },
        };
    }
}
