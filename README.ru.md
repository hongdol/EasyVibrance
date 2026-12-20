<h1 align="center">EasyVibrance</h1>

<p align="center"><a href="README.md">English</a> &nbsp;·&nbsp; <a href="README.ko.md">한국어</a> &nbsp;·&nbsp; <a href="README.ja.md">日本語</a> &nbsp;·&nbsp; <strong>Русский</strong></p>

<p align="center">
  <strong>Свои цвета для каждой игры.</strong><br>
  При переходе в игру EasyVibrance меняет яркость, контраст, гамму и насыщенность, а при выходе возвращает исходные цвета.
</p>

<p align="center">
  <a href="https://github.com/hongdol/EasyVibrance/releases/latest/download/EasyVibrance-win-x64.zip"><img src="https://img.shields.io/badge/Windows_x64-Download_ZIP-7258E8?style=for-the-badge&amp;labelColor=202639" alt="Скачать последнюю версию для Windows x64 в ZIP"></a>
  <a href="https://github.com/hongdol/EasyVibrance/releases/latest"><img src="https://img.shields.io/github/v/release/hongdol/EasyVibrance?style=for-the-badge&amp;color=57E0C3&amp;labelColor=202639&amp;label=Release" alt="Последняя версия и список изменений"></a>
</p>

<p align="center">
  <img src="assets/dashboard-ru.png" width="840" alt="Настройки ночного пресета и горячих клавиш для Escape from Tarkov в EasyVibrance">
</p>

## Быстрый старт

1. Распакуйте [последнюю версию](https://github.com/hongdol/EasyVibrance/releases/latest/download/EasyVibrance-win-x64.zip) в папку с правом записи и запустите `EasyVibrance.exe`.
2. Выберите игру из списка или нажмите **Добавить игру** и укажите исполняемый файл.
3. Нажмите **＋ Новый пресет** и настройте нужные параметры. Изменения сохраняются автоматически.

> [!TIP]
> Выберите дневной пресет, нажмите **Создать копию** и настройте её для ночных карт. В правом верхнем углу назначьте каждому пресету сочетание клавиш, чтобы переключаться во время игры.

## Основные действия

| Задача | Как выполнить |
| --- | --- |
| Сменить язык | Нажмите на название языка рядом с глобусом, выберите **Русский** и нажмите **Сохранить**. |
| Изменить порядок | Перетащите игру или пресет на нужное место. |
| Настроить каждый экран | Откройте **Выбор монитора → Выбрать** и укажите пресет для каждого экрана. |
| Поделиться | В разделе **Экспорт** скопируйте код или сохраните файл `.evpreset`. Чтобы импортировать файл, перетащите его в окно приложения. |
| Свернуть в трей | Нажмите <kbd>×</kbd> или <kbd>Alt</kbd> + <kbd>F4</kbd>. Чтобы вернуться, щёлкните значок в трее. |
| Выйти | Щёлкните правой кнопкой по значку в трее и выберите **Выход**. |

## Полезная информация

<details>
<summary><strong>Видеокарты и HDR</strong></summary>

Требуются Windows x64 и .NET Framework 4.7.2 или новее. Регулировка насыщенности зависит от поддержки монитора драйвером NVIDIA или AMD Radeon. Яркость, контраст и гамма меняются только при подтверждённом режиме SDR.

Чтобы сохранить калибровку гаммы, включите **только насыщенность**. Сначала закройте другие приложения цветокоррекции. Работа проверена на NVIDIA в режиме дублирования экранов с SDR. Оборудование AMD, расширенный рабочий стол и переключение HDR пока не проверялись.

</details>

<details>
<summary><strong>Настройки и обновления</strong></summary>

Настройки хранятся в `profiles.json` рядом с исполняемым файлом. При переходе на другой ПК скопируйте и этот файл. Код для обмена пресетами не содержит горячих клавиш и привязок к мониторам.

Нажмите на номер версии вверху, чтобы проверить и установить обновления. При включённом автообновлении проверенный пакет устанавливается при выборе **Выход** в трее. Исполняемый файл не имеет цифровой подписи.

</details>

<details>
<summary><strong>Восстановление цветов и журналы</strong></summary>

Если в диспетчере задач видны два процесса EasyVibrance, один из них отвечает за восстановление цветов. Если цвета не восстановились, верните прежнюю схему подключения мониторов и режим SDR, затем перезапустите приложение. Не удаляйте `recovery-v1.json` до завершения восстановления.

Нажмите <kbd>Win</kbd> + <kbd>R</kbd> и введите путь ниже, чтобы найти `app.log`. Журналы не отправляются автоматически.

```text
%LOCALAPPDATA%\hongdol\EasyVibrance\logs
```

</details>

<details>
<summary><strong>Сборка из исходного кода</strong></summary>

Выполните команды в PowerShell из корня репозитория. Тестовая сборка появится в `out/staging`.

```powershell
.\build.ps1 -Test
.\build.ps1 -Preview
.\build.ps1 -Staging
```

</details>

---

<p align="center">
  <a href="https://github.com/hongdol/EasyVibrance/issues">Сообщить об ошибке</a> ·
  <a href="notices/Components.md">Сторонние компоненты</a>
</p>

<p align="center">
  <a href="https://chzzk.naver.com/bdae4b7ed2d04ed4b56da6789f0d4fb1">CHZZK</a> ·
  <a href="https://www.youtube.com/@%ED%99%8D%EB%8F%8C_Hongdol">YouTube</a> ·
  <a href="https://discord.com/invite/AJQpqnF7Qp">Discord</a> ·
  <a href="https://github.com/hongdol">Hongdol GitHub</a>
</p>
