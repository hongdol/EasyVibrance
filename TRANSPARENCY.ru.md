# Как устроена EasyVibrance

[English](TRANSPARENCY.md) | [한국어](TRANSPARENCY.ko.md) | [日本語](TRANSPARENCY.ja.md) | **Русский** | [README](README.ru.md)

**Версия** | [Windows x64 v1.1.1](https://github.com/hongdol/EasyVibrance/releases/tag/v1.1.1) | [Исходный код `5b11033`](https://github.com/hongdol/EasyVibrance/tree/5b11033e830fa3a4e06a9815aa367d03902f4461)

> **1.4.0** | При временном сбое связи приложение повторно сверяет сохранённый ZIP с SHA-256, полученным в текущем сеансе. Хеш можно посмотреть и скопировать. История изменений включена в приложение. Описание новой версии берётся из обычного ответа GitHub и выводится как простой текст. Кнопка GitHub открывает страницу выбранного выпуска. Отложенная версия сохраняется в поле `deferredUpdate` файла `profiles.json` и не устанавливается при выходе. Совпадение SHA-256 подтверждает целостность ZIP, но не личность издателя. [ReleaseFeed.cs](src/ReleaseFeed.cs) [UpdatePanel.cs](src/UpdatePanel.cs)

> **1.3.0** | При включённой совместимости с HDR приложение использует те же функции Windows для экранов с подтверждённым HDR. Приложение проверяет значения и различает данные восстановления HDR и SDR. Совпадение значений не гарантирует видимого результата. [Output.cs](src/Output.cs) [Recovery.cs](src/Recovery.cs)

EasyVibrance меняет цветопередачу на выбранных мониторах. Во время игры можно переключаться между пресетами, например дневным и ночным. Настройки яркости и гаммы могут улучшить видимость в тёмных сценах. Они также влияют на всё остальное изображение на этих мониторах.

> **Перед использованием ознакомьтесь с правилами игры.** Здесь разработчик описывает работу программы. Этот документ не подтверждает одобрение со стороны издателя игры или разработчика античита и не гарантирует, что к аккаунту не применят санкции.

## Как применяются и отменяются настройки

1. При включённом автоприменении программа сопоставляет **имя процесса** активного окна со списком добавленных игр. Если у разных исполняемых файлов совпадают имена, к ним может применяться один профиль.
2. Программа применяет выбранный пресет к указанным мониторам. Для изменения яркости, контрастности и гаммы она использует таблицы гамма-коррекции Windows (`GetDeviceGammaRamp` и `SetDeviceGammaRamp`) только после подтверждения режима SDR. Насыщенность регулируется через Digital Vibrance в NVIDIA NVAPI или средства управления цветом AMD ADL, если они доступны.
3. При переходе в другую добавленную игру включается её профиль. При переходе на рабочий стол или в приложение вне списка, а также при отключении автоприменения программа пытается восстановить прежние параметры экрана. Сохранённые пресеты остаются без изменений.

[Session.cs](https://github.com/hongdol/EasyVibrance/blob/5b11033e830fa3a4e06a9815aa367d03902f4461/src/Session.cs) | [Output.cs](https://github.com/hongdol/EasyVibrance/blob/5b11033e830fa3a4e06a9815aa367d03902f4461/src/Output.cs) | [DisplayDriver.cs](https://github.com/hongdol/EasyVibrance/blob/5b11033e830fa3a4e06a9815aa367d03902f4461/src/DisplayDriver.cs) | [AmdSaturation.cs](https://github.com/hongdol/EasyVibrance/blob/5b11033e830fa3a4e06a9815aa367d03902f4461/src/AmdSaturation.cs)

## Доступ к процессам и горячие клавиши

В манифесте Windows указаны `asInvoker` и `uiAccess=false`. Программа наследует права запустившего её процесса. В таблице указаны права, которые EasyVibrance явно запрашивает при вызовах `OpenProcess`. Windows и .NET могут выполнять дополнительные внутренние вызовы.

| Задача | Реализация и исходный код |
| --- | --- |
| Отслеживание активного окна и завершения процесса | Программа получает уведомления `EVENT_SYSTEM_FOREGROUND` через `SetWinEventHook` вне процесса игры и периодически проверяет активное окно и PID. Для проверки завершения процесса запрашивается право `SYNCHRONIZE` (`0x00100000`). Если дескриптор недоступен, используется также свойство `HasExited` в .NET. [Session.cs](https://github.com/hongdol/EasyVibrance/blob/5b11033e830fa3a4e06a9815aa367d03902f4461/src/Session.cs) и [Dashboard.cs](https://github.com/hongdol/EasyVibrance/blob/5b11033e830fa3a4e06a9815aa367d03902f4461/src/Dashboard.cs) |
| Выбор игры и отображение значка | В списке видны имена процессов и заголовки главных окон текущего сеанса Windows. Если доступ разрешён, программа получает путь к исполняемому файлу с помощью `QueryFullProcessImageName` с правом `PROCESS_QUERY_LIMITED_INFORMATION` (`0x1000`). Значок извлекается из файла через `ExtractIconEx`. [RunningApps.cs](https://github.com/hongdol/EasyVibrance/blob/5b11033e830fa3a4e06a9815aa367d03902f4461/src/RunningApps.cs) и [ApplicationIcons.cs](https://github.com/hongdol/EasyVibrance/blob/5b11033e830fa3a4e06a9815aa367d03902f4461/src/ApplicationIcons.cs) |
| Распознавание Tarkov и Arena | Для `EscapeFromTarkov` и `EscapeFromTarkovArena` программа подставляет названия игр. Если сохранённый путь отсутствует или файл не найден, она проверяет стандартную папку Battlestate Games на системном диске. [Library.cs](https://github.com/hongdol/EasyVibrance/blob/5b11033e830fa3a4e06a9815aa367d03902f4461/src/Library.cs#L78-L91) |
| Смена пресета | Если горячие клавиши включены и у активной игры есть хотя бы два пресета, программа регистрирует назначенные сочетания через `RegisterHotKey`. Перед переключением она ещё раз проверяет, какая игра активна. [Shortcuts.cs](https://github.com/hongdol/EasyVibrance/blob/5b11033e830fa3a4e06a9815aa367d03902f4461/src/Shortcuts.cs) и [Session.cs](https://github.com/hongdol/EasyVibrance/blob/5b11033e830fa3a4e06a9815aa367d03902f4461/src/Session.cs) |

В этой версии программа не читает и не изменяет память игры, не внедряет код, не перехватывает вызовы рендеринга, не меняет игровые файлы, не анализирует изображение игры и не перехватывает игровой трафик. Она не имитирует действия игрока, не автоматизирует игровой процесс и не пытается обойти античит.

## Локальные данные и восстановление после сбоя

- **Профили.** Файл `profiles.json` и его резервные копии рядом с исполняемым файлом могут содержать названия игр, пути к файлам, пресеты, привязки мониторов и сочетания клавиш. В код для обмена и файл `.evpreset` входят названия игры и пресетов, значения параметров и список включённых эффектов. Пути, привязки мониторов и сочетания клавиш в них не входят. Перед отправкой проверьте названия. [Sharing.cs](https://github.com/hongdol/EasyVibrance/blob/5b11033e830fa3a4e06a9815aa367d03902f4461/src/Sharing.cs) | [Transfer.cs](https://github.com/hongdol/EasyVibrance/blob/5b11033e830fa3a4e06a9815aa367d03902f4461/src/Transfer.cs)
- **Восстановление.** Перед изменением настроек программа сохраняет исходные значения и идентификаторы мониторов в `%LOCALAPPDATA%\hongdol\EasyVibrance\recovery-v1.json`. Отдельный процесс `EasyVibrance.exe --watch` ожидает завершения приложения и пытается восстановить настройки после сбоя. Отключение монитора, HDR или ошибка драйвера могут помешать восстановлению. Сохраните файл, подключите монитор, при необходимости верните режим SDR и перезапустите программу для повторной попытки. [Recovery.cs](https://github.com/hongdol/EasyVibrance/blob/5b11033e830fa3a4e06a9815aa367d03902f4461/src/Recovery.cs)
- **Диагностика.** Журналы в `%LOCALAPPDATA%\hongdol\EasyVibrance\logs` содержат версии, время событий, идентификаторы процессов и потоков, внутренние события и трассировки ошибок. Проверьте содержимое файлов перед публикацией. [AppLog.cs](https://github.com/hongdol/EasyVibrance/blob/5b11033e830fa3a4e06a9815aa367d03902f4461/src/AppLog.cs)

## Сетевые запросы и обновления

Автоматические обновления включены по умолчанию. Их можно отключить в настройках и проверять обновления вручную. Перед проверкой программа может просмотреть имена процессов и отложить запрос, если запущена игра из списка. Она получает сведения о последнем релизе с `api.github.com` по HTTPS и может загрузить ZIP новой версии. GitHub получает версию приложения в заголовке User-Agent и обычные данные соединения, включая IP-адрес. Модуль обновления не отправляет списки процессов, профили или журналы.

Программа сверяет SHA-256 архива со значением на GitHub, проверяет содержимое и версию. Автоматическое обновление обычно устанавливается при выходе через меню в области уведомлений. При нажатии на внешнюю ссылку она открывается в браузере по умолчанию.

При загрузке ZIP разрешены перенаправления только на `release-assets.githubusercontent.com` и `objects.githubusercontent.com`. Файлы обновления сохраняются в папке `.easyvibrance-update` рядом с исполняемым файлом.

[UpdatePanel.cs](https://github.com/hongdol/EasyVibrance/blob/5b11033e830fa3a4e06a9815aa367d03902f4461/src/UpdatePanel.cs) | [ReleaseFeed.cs](https://github.com/hongdol/EasyVibrance/blob/5b11033e830fa3a4e06a9815aa367d03902f4461/src/ReleaseFeed.cs) | [Installer.cs](https://github.com/hongdol/EasyVibrance/blob/5b11033e830fa3a4e06a9815aa367d03902f4461/src/Installer.cs) | [Artwork.cs](https://github.com/hongdol/EasyVibrance/blob/5b11033e830fa3a4e06a9815aa367d03902f4461/src/Artwork.cs)

## Как проверить v1.1.1

Исполняемый файл не подписан. Выполните в PowerShell команду `Get-FileHash .\EasyVibrance-win-x64.zip -Algorithm SHA256` и сравните результат с хешем опубликованного архива ниже. Совпадение подтверждает идентичность загруженного файла опубликованному.

```text
4323f68e3783accd4523246e6019830864897839c4eeadaeb26f82536be7f929
```

Для сборки в Windows нужны Git, PowerShell и .NET Framework 4.7.2 или новее. Перед сборкой убедитесь, что HEAD указывает на `5b11033e830fa3a4e06a9815aa367d03902f4461`. Скрипт [build.ps1](https://github.com/hongdol/EasyVibrance/blob/5b11033e830fa3a4e06a9815aa367d03902f4461/build.ps1) загружает зависимости из NuGet и проверяет их хеши. Результат локальной сборки может отличаться от опубликованного архива.

```powershell
git clone --branch v1.1.1 --depth 1 https://github.com/hongdol/EasyVibrance.git
Set-Location EasyVibrance
git rev-parse HEAD
.\build.ps1 -Test
.\build.ps1 -Staging
```

[Манифест Windows](https://github.com/hongdol/EasyVibrance/blob/5b11033e830fa3a4e06a9815aa367d03902f4461/src/EasyVibrance.manifest) | [Сторонние компоненты](notices/Components.md)
