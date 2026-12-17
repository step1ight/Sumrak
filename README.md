<p align="center">
  <img src="docs/moon.png" width="72" height="72" alt="">
</p>

<h1 align="center">ScreenBlanker</h1>

<p align="center">
  <strong>Сумрак</strong> гасит выбранные экраны и возвращает окна на место.<br>
  <strong>Sumrak</strong> blanks selected monitors and puts your windows back when you're done.
</p>

<p align="center">
  Windows 10 / 11 &nbsp;·&nbsp; .NET Framework 4.8 &nbsp;·&nbsp;
  <a href="https://github.com/step1ight/ScreenBlanker/releases/tag/v1.1.1">v1.1.1</a> &nbsp;·&nbsp;
  <a href="LICENSE">ScreenBlanker License 1.0</a>
</p>

<p align="center">
  <a href="https://github.com/step1ight/ScreenBlanker/releases/latest/download/Sumrak.exe"><strong>↓ Скачать / Download Sumrak.exe</strong></a>
  &nbsp; · &nbsp;
  <a href="https://github.com/step1ight/ScreenBlanker/releases/latest">Релиз / Release</a>
</p>

---

<details name="screenblanker-language">
<summary><strong>English</strong> &nbsp;·&nbsp; Getting started, shortcuts and window placement</summary>

### Blank a screen without disconnecting it

Keep your main monitor on while watching a film or playing a game. Sumrak covers the other screen with a black window. Windows keeps the monitor connected and preserves the display layout.

![Sumrak with two example monitors, individual keyboard shortcuts and a timer](docs/monitors-en.png)

### Get started

1. Download [Sumrak.exe](https://github.com/step1ight/ScreenBlanker/releases/latest/download/Sumrak.exe) and run it. No installation or administrator account is required.
2. Click **Identify** to match the cards to your monitors. Sumrak detects connected screens automatically. Mirrored displays share one desktop surface and are controlled together.
3. Click **Assign** to set a global shortcut. Try **Ctrl + Alt + 1**. A single key such as **F8** also works, but other apps will no longer receive it while Sumrak is running.
4. Choose **Mode → Until toggled** or **Timer**. A timer can run from one second to 24 hours. Press the shortcut again to restore the screen early.
5. Click **Blank** or use the shortcut. To control several displays with one shortcut, open **Group** and select them.

### Get your picture back

| Action | Result |
| --- | --- |
| Double-click a black screen | Restore all monitors. |
| Press **Ctrl + Alt + F10** | Restore all monitors. If the shortcut is taken, use the alternative shown at the bottom of the window. |
| Move the mouse or press a key | Wake displays blanked by the idle timer. This also works when you blank the last visible display without a shortcut or timer. |
| Minimize Sumrak | Keep timers and shortcuts running in the system tray. |
| Quit Sumrak | Remove all black windows and return the windows Sumrak moved. |

### Window placement and startup

In **Settings → Move**, choose **All windows** to move windows to a visible monitor and return them to their original position and size when their monitor comes back. Choose **Sumrak only** to leave other apps in place. If you switch to this mode while a screen is blank, previously moved apps go back immediately.

<details>
<summary>Show settings</summary>

![English settings with language, window placement and startup controls](docs/settings-en.png)

</details>

- **Blank monitors when idle** lets you pick the screens and the inactivity interval. **Keep the computer and displays awake** controls automatic sleep separately.
- **Start with Windows** is off by default. When enabled, Sumrak starts in the tray with all monitors visible. Idle timing starts after your first input. Disable startup before moving or deleting the EXE.
- Change the interface language under **Settings → Language**. **EU** selects English and **RU** selects Russian. Settings are stored in `%LOCALAPPDATA%\Sumrak\settings.xml`. Window positions and active blackouts stay in memory only.

### Limitations

Blanking leaves the monitor powered on. Use the Windows lock screen for privacy. Exclusive fullscreen games and secure system dialogs can appear over the black window. Elevated apps and windows that manage their own positions may resist moving. If a monitor is disconnected or its geometry changes, Sumrak can discard old positions to avoid moving windows off screen.

<details>
<summary>Build and test on Windows</summary>

From the repository root in PowerShell, run

```powershell
.\src\build.ps1
.\tests\run.ps1
```

The build uses the .NET Framework C# compiler and embeds the artwork, WPF theme and license in `src\Sumrak.exe`. The test suite uses a separate Windows desktop. For the complete window placement tests, use two monitors in extended desktop mode.

</details>

### License

Original author of [ScreenBlanker](https://github.com/step1ight/ScreenBlanker) — **step1ight**, © 2026. The [ScreenBlanker License](LICENSE) allows free use, modification and redistribution under its terms. Selling the software or modified versions requires separate written permission from step1ight. Click the **ⓘ** icon next to Settings to read the full license in the app.

</details>

<details name="screenblanker-language" open>
<summary><strong>Русский</strong> &nbsp;·&nbsp; Быстрый старт, горячие клавиши и перенос окон</summary>

### Как погасить экран без отключения монитора

Смотри фильм или играй на основном мониторе, пока второй экран остаётся чёрным. «Сумрак» закрывает его чёрным окном. Windows по-прежнему видит монитор и сохраняет расположение экранов.

![Два демонстрационных монитора в «Сумраке» с отдельными клавишами и таймером](docs/monitors-ru.png)

### Быстрый старт

1. Скачай [Sumrak.exe](https://github.com/step1ight/ScreenBlanker/releases/latest/download/Sumrak.exe) и запусти его. Установка и права администратора не нужны.
2. Нажми **«Определить»**, чтобы увидеть номера экранов. «Сумрак» сам обнаружит подключённые мониторы. В режиме дублирования экраны показывают один рабочий стол и управляются вместе.
3. Нажми **«Назначить»** и задай горячую клавишу. Например, **Ctrl + Alt + 1**. Можно выбрать и одну клавишу, например **F8**. Пока «Сумрак» работает, другие программы перестанут получать её нажатия.
4. Открой **«Режим»** и выбери **«До повтора»** или **«По таймеру»**. Время задаётся от секунды до 24 часов. Повторное нажатие вернёт картинку раньше.
5. Нажми **«Погасить»** или используй горячую клавишу. Чтобы управлять несколькими мониторами одной клавишей, открой **«Группа»** и отметь нужные экраны.

### Как вернуть изображение

| Действие | Что произойдёт |
| --- | --- |
| Дважды щёлкнуть по чёрному экрану | Включатся все экраны. |
| Нажать **Ctrl + Alt + F10** | Включатся все экраны. Если сочетание занято, актуальная комбинация появится внизу окна. |
| Подвигать мышью или нажать клавишу | Включатся экраны, погашенные после простоя. Это сработает и для последнего видимого экрана, если ты погасил его без горячей клавиши и таймера. |
| Свернуть «Сумрак» | Таймеры и горячие клавиши продолжат работать в трее. |
| Закрыть «Сумрак» | Все экраны включатся, а перемещённые окна вернутся на свои места. |

### Перенос окон и автозапуск

Открой **«Настройки»** и в строке **«Переносить»** выбери **«Все окна»**, чтобы переносить окна на видимый экран. Когда исходный монитор включится, «Сумрак» вернёт окнам прежнее положение и размер. В режиме **«Только Сумрак»** остальные приложения останутся на месте. Если переключиться на этот режим во время затемнения, ранее перенесённые окна сразу вернутся на исходный экран.

<details>
<summary>Показать настройки</summary>

![Выбор языка, режима переноса окон и автозапуска](docs/settings-ru.png)

</details>

- **«Гасить после простоя»** позволяет выбрать мониторы и время бездействия. Параметр **«Не давать ПК и экранам засыпать»** управляет переходом в спящий режим отдельно.
- **«Запускать вместе с Windows»** по умолчанию выключено. При автозапуске «Сумрак» открывается в трее со всеми видимыми экранами. Отсчёт простоя начинается после первого действия мышью или клавиатурой. Перед переносом или удалением EXE выключи автозапуск.
- Язык меняется в **«Настройки → Язык»**. **RU** — русский, **EU** — английский. Настройки хранятся в `%LOCALAPPDATA%\Sumrak\settings.xml`. Позиции окон и активные затемнения хранятся только в памяти.

### Ограничения

Во время затемнения питание монитора остаётся включённым. Для защиты доступа к компьютеру используй блокировку Windows. Игры в эксклюзивном полноэкранном режиме и защищённые системные окна могут появляться поверх затемнения. Программы с повышенными правами или собственным управлением окнами могут отклонить перенос. При отключении монитора или изменении его геометрии «Сумрак» может сбросить старые координаты, чтобы окна не оказались за пределами рабочего стола.

<details>
<summary>Сборка и тесты в Windows</summary>

Из корня репозитория в PowerShell выполни команды

```powershell
.\src\build.ps1
.\tests\run.ps1
```

Скрипт использует компилятор C# из .NET Framework и встраивает графику, тему WPF и лицензию в `src\Sumrak.exe`. Тесты запускаются на отдельном рабочем столе Windows. Для полной проверки переноса окон нужны два монитора в режиме расширения.

</details>

### Лицензия

Автор оригинальной программы [ScreenBlanker](https://github.com/step1ight/ScreenBlanker) — **step1ight**, © 2026. [Лицензия ScreenBlanker](LICENSE) разрешает бесплатно использовать, изменять и распространять программу на её условиях. Для продажи программы и модификаций требуется отдельное письменное разрешение step1ight. Чтобы прочитать лицензию в приложении, нажми значок **ⓘ** рядом с настройками.

</details>
