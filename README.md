# NotPipeWP — порт notPipe 0.3.0 на Windows Phone 8.1 (Silverlight, .xap)

Клиент YouTube для Nokia Lumia 640 и других WP 8.1 / Windows 10 Mobile. Сам к YouTube не ходит:
метаданные и ссылки на видео берёт у серверов Invidious, Piped, yt2009 и YtAPILegacy
(как оригинальный notPipe, логика выбора сервера и fallback перенесена 1:1).

**Статус: код написан без компиляции и запуска** (в среде, где он писался, нет ни Visual Studio, ни компилятора C#).
Прогнаны только статические проверки. Ожидай несколько ошибок компиляции при первой сборке и пришли их список.

## Что перенесено

| notPipe (Java) | здесь (C#) |
|---|---|
| `api/Manager` (случайный сервер, fallback, удаление мёртвых) | `Core/Manager.cs` |
| `api/Invidious`, `Piped`, `YtApiLegacy`, `Yt2009` | `Core/*.cs`, все методы async |
| `http/HttpClient` | `Core/Http.cs` (таймауты, обход кеша WP, ручной редирект) |
| `config/*`, `util/InstancesUpdater` | `Core/Config.cs` (IsolatedStorage, обновление списка с URL) |
| NNJSON | Json.NET + `Core/Json.cs` (та же семантика: нет ключа = исключение) |
| `Utils` (даты, числа, `cleanHtml`) | `Core/Util.cs`, тексты на русском |
| MainActivity / VideoActivity / ChannelActivity / SettingsActivity | `MainPage`, `VideoPage`, `ChannelPage`, `SettingsPage` |

Не переносилось: конвертация в MPEG-4/H.263 (на Lumia 640 H.264 аппаратный), SSLDisabler, костыли под Android 1.5–4.3.

## Что умеет

- Популярное, поиск, похожие видео, комментарии, каналы (новые / популярные).
- Плеер на `MediaElement`: пуск/пауза, перемотка, поворот телефона = полный экран, экран не гаснет.
- Качество 360/480/720/1080p (480p+ только yt2009 и YtAPILegacy).
- Если сервер не отдаёт видео, автоматически пробуются другие (до 3 раз); в меню плеера есть «другой сервер» и «внешний плеер» (встроенный плеер Windows Phone).
- Настройки: качество, внешний плеер по умолчанию, URL списка серверов и свой список вручную.

## Быстрая сборка одним батником

Нужна Visual Studio 2013 или 2015 с Windows Phone SDK 8.1 (VS 2017 и новее WP 8.1 Silverlight не собирают).

1. Распакуй архив, запусти `build.bat`.
   Он сам найдёт MSBuild, скачает `nuget.exe` и Newtonsoft.Json, соберёт проект и положит `NotPipeWP.xap` рядом.
2. Подключи телефон по USB, разблокируй экран, запусти `deploy.bat`: установка и запуск на устройстве.
   Или всё сразу: `build.bat deploy`.

Другие режимы: `build.bat debug` (Debug-сборка), `deploy.bat list` (список устройств), `deploy.bat emulator`, `deploy.bat uninstall`.

Для установки телефон должен быть зарегистрирован для разработки (Windows Phone Developer Registration из состава SDK).
Если `build.bat` упал, скопируй строки с `error` и пришли их мне. Если не работает сам `.csproj`,
остаётся ручной способ ниже (он не использует `NotPipeWP.csproj`).

## Как собрать вручную через Visual Studio

1. Visual Studio 2013/2015 с Windows Phone SDK 8.1 (Windows 10 или виртуалка).
2. File → New Project → Visual C# → Windows Phone → **Windows Phone App** (Silverlight, цель 8.1).
   **Имя проекта строго `NotPipeWP`**, от него зависят namespace и пути ресурсов.
3. В проекте удали шаблонный `MainPage.xaml` (вместе с `.cs`).
4. Скопируй содержимое этой папки в папку проекта и добавь через Add → Existing Item:
   `Core\*.cs`, `Resources\Templates.xaml`, `Converters.cs`, `UiHelper.cs`,
   `MainPage`, `VideoPage`, `ChannelPage`, `SettingsPage` (все .xaml и .xaml.cs).
   `App.xaml` и `App.xaml.cs` шаблона не трогай.
5. Build Action: у всех `.xaml` = **Page**, у всех `.cs` = **Compile**
   (у `Templates.xaml` часто ставится Resource или Content, исправь на Page).
6. NuGet: `Install-Package Newtonsoft.Json`.
7. `Properties\WMAppManifest.xml` → Capabilities: должны быть `ID_CAP_NETWORKING` и `ID_CAP_MEDIALIB_PLAYBACK`
   (в шаблоне обычно есть).
8. Release | ARM, Deploy на телефон (нужна developer-регистрация устройства). Готовый `.xap` лежит в `Bin\ARM\Release`.

В коде нет C# 6, так что соберётся и в VS 2013.

## Перед первым запуском проверь серверы

Всё держится на чужих серверах, которые YouTube регулярно банит. Открой в браузере телефона или компьютера
`http://144.31.189.129/notPipe.json`: если пришёл JSON со списками, при запуске приложение подтянет их само.
Единственный зашитый сервер (`http://45.132.96.44:2823`) может быть мёртв; живые серверы всегда можно вписать
в Настройки → «Свой список».

## Известные риски

- HTTPS-серверы: проверку сертификатов на WP отключить нельзя, а TLS 1.2 на старых сборках WP 8.1 нестабилен.
  Надёжнее всего работают серверы по обычному HTTP (так в оригинале и задумано).
- Перемотка в `MediaElement` зависит от того, поддерживает ли сервер Range-запросы.
- Исходный notPipe: https://github.com/gohoski/notPipe (WTFPL, NNJSON — MIT).

## Лицензия и благодарности

NotPipeWP — неофициальный порт клиента NotPipe для Windows Phone 8.1 / Windows 10 Mobile.
Огромное спасибо **gohoski**, автору NotPipe, за код, идею и весь проект: без него порта бы не было.
Спасибо и авторам серверов Invidious, Piped, yt2009 и yt-api-legacy.

Код порта передан в общественное достояние по **CC0 1.0** (файл `LICENSE`): делайте что угодно, без претензий.
Сторонние компоненты (Json.NET — MIT и др.) описаны в `THIRD-PARTY-NOTICES.txt`.
В приложении: меню «...» → «о программе» и «лицензия».

## Светлая и тёмная тема

Приложение берёт цвета из системной темы телефона (Настройки → Персонализация), поэтому работает и со светлой,
и с тёмной. Фиксированный чёрный фон только у окна плеера и у плашки длительности на миниатюре.
