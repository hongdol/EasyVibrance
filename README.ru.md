<h1 align="center">EasyVibrance</h1>

<p align="center"><a href="https://github.com/hongdol/EasyVibrance/blob/main/README.md">English</a> &nbsp;&nbsp; <a href="https://github.com/hongdol/EasyVibrance/blob/main/README.ko.md">한국어</a> &nbsp;&nbsp; <a href="https://github.com/hongdol/EasyVibrance/blob/main/README.ja.md">日本語</a> &nbsp;&nbsp; <strong>Русский</strong></p>

<p align="center">
  <strong>Свои цвета для каждой игры.</strong><br>
  EasyVibrance меняет яркость, контраст, гамму и насыщенность в игре и возвращает исходные цвета при переходе на рабочий стол.
</p>

<p align="center">
  <a href="https://github.com/hongdol/EasyVibrance/releases/latest/download/EasyVibrance-win-x64.zip"><img src="https://img.shields.io/badge/Windows_x64-Download_ZIP-7258E8?style=for-the-badge&amp;labelColor=202639" alt="Скачать последнюю версию для Windows x64 в ZIP"></a>
  <a href="https://github.com/hongdol/EasyVibrance/releases/latest"><img src="https://img.shields.io/github/v/release/hongdol/EasyVibrance?style=for-the-badge&amp;color=57E0C3&amp;labelColor=202639&amp;label=Release" alt="Последняя версия и список изменений"></a>
  <a href="https://github.com/hongdol/EasyVibrance/releases"><img src="https://img.shields.io/github/downloads/hongdol/EasyVibrance/total?style=for-the-badge&amp;color=78B9FF&amp;labelColor=202639&amp;label=Downloads" alt="Общее число скачиваний всех версий"></a>
</p>

<p align="center">
  <img src="https://raw.githubusercontent.com/hongdol/EasyVibrance/main/assets/dashboard-ru.png" width="840" alt="Настройки ночного пресета и горячих клавиш для Escape from Tarkov в EasyVibrance">
</p>

## Быстрый старт

При первом запуске интерфейс на корейском. Нажмите **한국어** рядом с глобусом, затем выберите **Русский**. Язык изменится сразу, а выбор сохранится автоматически.

1. Полностью распакуйте [ZIP-архив](https://github.com/hongdol/EasyVibrance/releases/latest/download/EasyVibrance-win-x64.zip) в папку с правом записи и запустите `EasyVibrance.exe`.
2. Нажмите **Добавить игру**. Найдите игру в списке **Запущенные процессы** или нажмите **Выбрать файл игры** и укажите её `.exe`. Если оставить название пустым, оно заполнится автоматически.
3. Настройте готовый пресет или нажмите **＋ Новый пресет**. В новом пресете все эффекты выключены. Переместите ползунок, чтобы включить эффект. Изменения сохраняются автоматически.
4. Вернитесь в игру и проверьте цвета. При переходе на рабочий стол или в приложение, которого нет в списке, вернутся исходные цвета.

> [!TIP]
> Для ночной карты выберите дневной пресет и нажмите **Создать копию**. Если у игры есть хотя бы два пресета, их можно переключать во время игры. По умолчанию используются сочетания от `Ctrl + Alt + 1` до `Ctrl + Alt + 9`. Их можно изменить в правом верхнем углу.

## Основные действия

| Задача | Как выполнить |
| --- | --- |
| Сравнить с оригиналом | Создайте пресет со всеми выключенными эффектами и переключитесь на него горячими клавишами. При отключении эффекта его значение сохраняется. |
| Приостановить | Отключите **Автоприменение для игр**, чтобы приостановить и цветокоррекцию, и горячие клавиши. |
| Изменить порядок | Перетащите игру или пресет на нужное место. |
| Настроить каждый экран | По умолчанию выбран основной монитор. Под разделом **Настройка цвета** нажмите кнопку монитора, затем **Выбрать**. Задайте пресет для каждого экрана и нажмите **Сохранить**. Одно сочетание клавиш переключает всю комбинацию. |
| Поделиться | В разделе **Экспорт** скопируйте код или сохраните файл `.evpreset`. Полученный файл перетащите в окно приложения. |
| Использовать код | Откройте **Импорт**, вставьте код, нажмите **Проверить код** и выберите игру. |
| Свернуть в трей | Нажмите <kbd>×</kbd> или <kbd>Alt</kbd> + <kbd>F4</kbd>. Чтобы вернуться, щёлкните значок в трее. |
| Выйти | Щёлкните правой кнопкой по значку в трее и выберите **Выход**. |

## Полезная информация

<details>
<summary><strong>Почему цвета в игре не меняются?</strong></summary>

- Убедитесь, что выбранный `.exe` открывает окно игры, и сделайте это окно активным.
- Включите **Автоприменение для игр** и нужные эффекты. Для переключения с клавиатуры включите **Горячие клавиши в игре**.
- Проверьте выбранный монитор. В режиме дублирования Windows управляет экранами как одним. Для раздельной настройки выберите **Расширить**.
- Закройте другие приложения цветокоррекции. В режиме HDR регулировка яркости, контраста и гаммы недоступна.

</details>

<details>
<summary><strong>Видеокарты и HDR</strong></summary>

Требуются Windows x64 и .NET Framework 4.7.2 или новее. Регулировка насыщенности зависит от поддержки монитора драйвером NVIDIA или AMD Radeon. Яркость, контраст и гамма меняются только при подтверждённом режиме SDR.

Чтобы сохранить калибровку гаммы, включите **только насыщенность**. Работа проверена на NVIDIA в режиме дублирования экранов с SDR. Оборудование AMD, расширенный рабочий стол и переключение HDR пока не проверялись.

</details>

<details>
<summary><strong>Настройки и обновления</strong></summary>

Настройки хранятся в `profiles.json` рядом с исполняемым файлом. При переходе на другой ПК скопируйте и этот файл. Код для обмена пресетами не содержит горячих клавиш и привязок к мониторам.

Нажмите на номер версии вверху, чтобы проверить и установить обновления. По умолчанию автообновление включено. Проверенный пакет устанавливается при выборе **Выход** в трее. Исполняемый файл не имеет цифровой подписи.

</details>

<details>
<summary><strong>Восстановление цветов и журналы</strong></summary>

Второй процесс EasyVibrance в диспетчере задач восстанавливает исходные настройки экрана после сбоя. Сохранённые пресеты остаются без изменений. Если цвета не вернулись, проверьте подключение мониторов и режим SDR. При следующем запуске приложение повторит попытку восстановления. До её завершения не удаляйте `recovery-v1.json`.

Нажмите <kbd>Win</kbd> + <kbd>R</kbd> и введите путь ниже, чтобы найти `app.log`. Журналы не отправляются автоматически.

```text
%LOCALAPPDATA%\hongdol\EasyVibrance\logs
```

</details>

<details>
<summary><strong>Сборка из исходного кода</strong></summary>

Выполните команды в Windows PowerShell из корня репозитория. Результаты `-Test` и `-Preview` сохраняются в `out/tests`. Команда с `-Staging` создаёт приложение в `out/staging`.

```powershell
.\build.ps1 -Test
.\build.ps1 -Preview
.\build.ps1 -Staging
```

</details>

---

<p align="center">
  <a href="https://github.com/hongdol/EasyVibrance/issues">Сообщить об ошибке</a> &nbsp;&nbsp;
  <a href="notices/Components.md">Сторонние компоненты</a>
</p>

<p align="center">
  <a href="https://chzzk.naver.com/bdae4b7ed2d04ed4b56da6789f0d4fb1">CHZZK</a> &nbsp;&nbsp;
  <a href="https://www.youtube.com/@%ED%99%8D%EB%8F%8C_Hongdol">YouTube</a> &nbsp;&nbsp;
  <a href="https://discord.com/invite/AJQpqnF7Qp">Discord</a> &nbsp;&nbsp;
  <a href="https://github.com/hongdol">Hongdol GitHub</a>
</p>
