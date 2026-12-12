# Конвертер изображений в ASCII-арт и обратно / Image-to-ASCII Art and Text-to-Image Converter

---

## Аннотация / Abstract

**Русский**:  
*AsciiArtGenerator* — это приложение на C#, которое преобразует цифровые изображения в текстовую ASCII-графику и текстовые файлы в изображения. Программа поддерживает оттенки серого, цветной режим, дизеринг (Floyd-Steinberg, Bayer), настройку яркости/контраста, фильтр резкости и экспорт в HTML или PNG. Этот документ представляет собой научную статью, подробно описывающую алгоритмы, их математические основы и реализацию, с акцентом на обучение начинающих программистов.

**English**:  
*AsciiArtGenerator* is a C# application that converts digital images into ASCII art and text files into images. It supports grayscale mapping, color rendering, dithering (Floyd-Steinberg, Bayer), brightness/contrast adjustments, sharpening filter, and export to HTML or PNG. This document serves as a scientific paper, detailing the algorithms, their mathematical foundations, and implementation, with a focus on educating novice programmers.

---

## Введение / Introduction

**Русский**:  
ASCII-арт — это форма визуального представления изображений с помощью текстовых символов, возникшая в 1960-х годах из-за ограничений ранних компьютеров, таких как телетайпы и матричные принтеры. С развитием цифровой обработки изображений появились автоматизированные инструменты для создания ASCII-арта, а современные реализации используют символы Unicode для повышения детализации. *AsciiArtGenerator* предлагает гибкий инструмент для преобразования изображений в текст и текста в изображения, включая дизеринг, цвет и Unicode-символы. Проект служит утилитой и учебным пособием для изучения обработки изображений и алгоритмов.

**English**:  
ASCII art is a visual representation of images using text characters, originating in the 1960s due to hardware limitations like teletypes and line printers. With digital image processing, automated ASCII art tools emerged, and modern implementations leverage Unicode for enhanced detail. *AsciiArtGenerator* provides a versatile tool for converting images to text and text to images, supporting dithering, color, and Unicode symbols. It serves as both a utility and an educational resource for learning image processing and algorithms.

Для дополнительной информации / For more information: [ASCII Art - Wikipedia](https://en.wikipedia.org/wiki/ASCII_art).

## Quick Start Guide for Visual Studio / Быстрый старт для Visual Studio

**English**:  
Follow these steps to download and use *AsciiArtGenerator* with Visual Studio (VS 2022 recommended, Windows and .NET 8 SDK required).

1. **Clone the Repository**:  
   Open Visual Studio > **File > Clone Repository** > Enter `https://github.com/SavelyZhukov007/ASCIIArtGenerator.git` > Choose a local path (e.g., `C:\Projects\ASCIIArtGenerator`) > Clone.

2. **Open the Project**:  
   In VS, go to **File > Open > Project/Solution** > Navigate to the cloned folder and select the `.csproj` or `.sln` file > Open.

3. **Build the Project**:  
   Install the .NET 8 SDK on Windows (download from [dotnet.microsoft.com](https://dotnet.microsoft.com)). In VS, press **Ctrl+Shift+B** (Build > Build Solution) to compile.

4. **Run in Interactive Mode**:  
   Press **F5** (Debug > Start Debugging) to run in interactive mode. Select an input type, then follow the prompts for the compatible output and processing options.

5. **Run with Command-Line Arguments**:  
   In VS, go to **Project > Properties > Debug > Application arguments** > Add arguments (e.g., `"C:\test.jpg" -s 4 -d super -h`). Press **F5** to run. Outputs will be saved as specified (TXT/HTML/PNG).

**Русский**:  
Следуйте этим шагам, чтобы скачать и использовать *AsciiArtGenerator* в Visual Studio (рекомендуется VS 2022, требуются Windows и .NET 8 SDK).

1. **Клонируйте репозиторий**:  
   Откройте Visual Studio > **File > Clone Repository** > Введите `https://github.com/SavelyZhukov007/ASCIIArtGenerator.git` > Выберите локальную папку (например, `C:\Projects\ASCIIArtGenerator`) > Клонировать.

2. **Откройте проект**:  
   В VS: **File > Open > Project/Solution** > Перейдите в папку клона, выберите файл `.csproj` или `.sln` > Открыть.

3. **Соберите проект**:  
   Установите .NET 8 SDK в Windows (скачать с [dotnet.microsoft.com](https://dotnet.microsoft.com)). Нажмите **Ctrl+Shift+B** (Build > Build Solution) для компиляции.

4. **Запустите в интерактивном режиме**:  
   Нажмите **F5** (Debug > Start Debugging) для запуска в интерактивном режиме. Выберите тип источника и следуйте подсказкам по формату результата и обработке.

5. **Запустите с аргументами командной строки**:  
   В VS: **Project > Properties > Debug > Application arguments** > Добавьте аргументы (например, `"C:\test.jpg" -s 4 -d super -h`). Нажмите **F5** для запуска. Результаты сохранятся в указанных форматах (TXT/HTML/PNG).
---

## Методы и алгоритмы / Methods and Algorithms

**Русский**:  
Здесь описаны ключевые алгоритмы преобразования изображений в ASCII-арт и текста в изображения, их математические основы и реализация в коде.

**English**:  
This section describes the core algorithms for image-to-ASCII and text-to-image conversion, their mathematical foundations, and code implementation.

### Базовое преобразование в оттенки серого / Basic Grayscale Conversion

**Русский**:  
Базовый метод преобразует изображение в ASCII, уменьшая его размер и сопоставляя яркость пикселей с символами. Для каждого пикселя вычисляется яркость по формуле:  
```
Яркость = 0.299 * R + 0.587 * G + 0.114 * B
```  
где R, G, B — значения красного, зеленого и синего (0–255). Эта формула учитывает восприятие яркости человеческим глазом, где зеленый имеет наибольший вес. Яркость нормализуется (0–1) и сопоставляется с индексом в палитре символов, отсортированной от плотных (например, `#`) к легким (например, ` `). Метод прост, но теряет детали в градиентах.  
Для изучения: [Image to ASCII - The Coding Train](https://thecodingtrain.com/challenges/166-image-to-ascii/).

**English**:  
The basic method converts an image to ASCII by downsampling it and mapping pixel brightness to characters. Brightness is calculated as:  
```
Brightness = 0.299 * R + 0.587 * G + 0.114 * B
```  
where R, G, B are red, green, blue values (0–255). This formula reflects human brightness perception, with green weighted highest. Brightness is normalized (0–1) and mapped to an index in a character palette, sorted from dense (e.g., `#`) to light (e.g., ` `). This method is simple but loses detail in gradients.  
For learning: [Image to ASCII - The Coding Train](https://thecodingtrain.com/challenges/166-image-to-ascii/).

### Цветной режим / Color Support

**Русский**:  
Цветной ASCII-арт сохраняет RGB-цвета пикселей, отображая их через цвет символов. В консоли это ограниченно (ANSI-коды), но лучший результат достигается при экспорте в HTML, где каждый символ оборачивается в `<span>` с цветом в формате `#RRGGBB`. Это улучшает визуальную точность, но требует поддержки цветного отображения.

**English**:  
Color ASCII art preserves pixel RGB colors, rendering characters with matching foreground colors. In the console, this is limited (ANSI codes), but better results are achieved with HTML export, where each character is wrapped in a `<span>` with a `#RRGGBB` color. This enhances visual fidelity but requires color-capable viewers.

### Алгоритмы дизеринга / Dithering Algorithms

Дизеринг устраняет полосы от квантования, добавляя контролируемый шум.  
Dithering eliminates banding from quantization by adding controlled noise.

#### Дизеринг Флойд-Стейнберга / Floyd-Steinberg Dithering

**Русский**:  
Алгоритм Флойд-Стейнберга (1976) сканирует изображение слева направо, сверху вниз. Для каждого пикселя:  
1. Квантуем яркость (например, до 0 или 255 в бинарном режиме).  
2. Вычисляем ошибку: `ошибка = старая_яркость - новая_яркость`.  
3. Распределяем ошибку на соседние пиксели:  
   - Справа: `7/16 * ошибка`  
   - Слева снизу: `3/16 * ошибка`  
   - Снизу: `5/16 * ошибка`  
   - Справа снизу: `1/16 * ошибка`  
Это сохраняет тональные переходы. Подробности: [Floyd–Steinberg dithering - Wikipedia](https://en.wikipedia.org/wiki/Floyd%E2%80%93Steinberg_dithering).

**English**:  
Floyd-Steinberg dithering (1976) scans the image left-to-right, top-to-bottom. For each pixel:  
1. Quantize brightness (e.g., to 0 or 255 in binary mode).  
2. Compute error: `error = old_brightness - new_brightness`.  
3. Distribute error to neighbors:  
   - Right: `7/16 * error`  
   - Below-left: `3/16 * error`  
   - Below: `5/16 * error`  
   - Below-right: `1/16 * error`  
This preserves tonal transitions. Details: [Floyd–Steinberg dithering - Wikipedia](https://en.wikipedia.org/wiki/Floyd%E2%80%93Steinberg_dithering).

#### Дизеринг Байера / Bayer Dithering

**Русский**:  
Дизеринг Байера использует матрицу порогов 4x4:  
```
 0  8  2 10
12  4 14  6
 3 11  1  9
15  7 13  5
```  
Порог в позиции (x, y) равен `(матрица[y % 4, x % 4] + 0.5) / 16`. Если нормализованная яркость выше порога, выбирается светлый символ. Центры интервалов гарантируют, что чисто белый фон останется белым. Подробности: [Ordered dithering - Wikipedia](https://en.wikipedia.org/wiki/Ordered_dithering).

**English**:  
Bayer dithering uses a 4x4 threshold matrix:  
```
 0  8  2 10
12  4 14  6
 3 11  1  9
15  7 13  5
```  
The threshold at (x, y) is `(matrix[y % 4, x % 4] + 0.5) / 16`. A normalized value above the threshold selects the light symbol. Using interval midpoints keeps pure white and black uniform. Details: [Ordered dithering - Wikipedia](https://en.wikipedia.org/wiki/Ordered_dithering).

### Продвинутый режим / Advanced Pattern-Matching

**Русский**:  
Продвинутый режим делит изображение на блоки (8x8 пикселей) и сравнивает их яркостные узоры с шаблонами символов. Шаблоны создаются путем рендеринга символов в bitmap (с помощью GDI+ в шрифте Courier New) и вычисления их яркости. Лучший символ выбирается по минимальной разнице:  
```
разница = sqrt(сумма((яркость_блока - яркость_символа)^2))
```  
Это повышает детализацию для структурированных изображений. Изучите: [Pattern Matching in Computer Vision](https://en.wikipedia.org/wiki/Template_matching).

**English**:  
The advanced mode divides the image into 8x8 pixel blocks and matches their brightness patterns to character templates. Templates are generated by rendering characters to bitmaps (using GDI+ with Courier New font) and computing brightness. The best character minimizes:  
```
difference = sqrt(sum((block_brightness - char_brightness)^2))
```  
This enhances detail for structured images. Study: [Pattern Matching in Computer Vision](https://en.wikipedia.org/wiki/Template_matching).

### Супер-режим с Unicode / Super Mode with Unicode

**Русский**:  
Супер-режим использует расширенную палитру Unicode-символов (например, █, ▒), в исходном порядке палитры. Яркость пикселя отображается на индекс символа, что дает более плавные градиенты. Подробности о Unicode: [Unicode - Wikipedia](https://en.wikipedia.org/wiki/Unicode).

**English**:  
Super mode uses an extended Unicode character palette (e.g., █, ▒), in the original palette order. Pixel brightness maps to a character index, providing smoother gradients. Details on Unicode: [Unicode - Wikipedia](https://en.wikipedia.org/wiki/Unicode).

### Настройка изображения / Image Adjustments

**Русский**:  
Яркость и контраст настраиваются для каждого пикселя:  
```
цвет' = (цвет / 255 * (1 + контраст) + яркость) * 255
```  
Значения ограничиваются [0, 255]. Инверсия: `255 - цвет`. Фильтр резкости использует ядро свертки для повышения четкости краев.

**English**:  
Brightness and contrast adjust each pixel:  
```
color' = (color / 255 * (1 + contrast) + brightness) * 255
```  
Values are clamped to [0, 255]. Inversion: `255 - color`. The sharpening filter uses a convolution kernel to enhance edge clarity.

### Преобразование текста в изображение / Text-to-Image Conversion

**Русский**:  
Метод преобразует текстовый файл в PNG-изображение, рендеря текст в шрифте Courier New на белом фоне с черным цветом. Размер изображения определяется длиной строк и высотой шрифта.

**English**:  
The method converts a text file to a PNG image, rendering text in Courier New font on a white background with black color. Image size is determined by line length and font height.

### Полноцветный символьный портрет / Full-Color Character Portrait

**Русский**:  
Режим создает PNG-изображение, где каждый пиксель заменяется символом из Unicode-палитры, окрашенным в цвет исходного пикселя. Учитывается прозрачность пикселей.

**English**:  
This mode creates a PNG image where each pixel is replaced by a Unicode character, colored to match the original pixel. Pixel transparency is considered.

---

## Сборка и запуск / Build and run

Для графических операций нужна Windows с .NET 8 и System.Drawing.Common. Команды запускайте из папки с `ASCIIPhotoConverter.sln`. Без параметров откроется интерактивный режим.

Graphics operations require Windows with .NET 8 and System.Drawing.Common. Run these commands from the solution directory. Omit arguments for interactive mode.

```powershell
dotnet build ASCIIPhotoConverter.sln -c Release
dotnet test ASCIIPhotoConverter.sln -c Release
dotnet run --project ASCIIPhotoConverter -- --help
dotnet run --project ASCIIPhotoConverter
dotnet run --project ASCIIPhotoConverter -- "photo.jpg" -s 4 -d super -h
dotnet run --project ASCIIPhotoConverter -- "input.txt" -j -o "output.png"
```

## Параметры / Options

| Параметр | Назначение | Effect |
| --- | --- | --- |
| `-s N` | Делит ширину на N, высоту на 2N. По умолчанию N = 4, минимум 1 | Divide width by N and height by 2N. Default 4, minimum 1 |
| `-o "путь"` | Сохраняет по указанному пути. Расширение само по себе не меняет формат | Set the output path. The extension alone does not select a format |
| `-p " .o#"` | Палитра от светлого к тёмному. Пробелы значимы | Override the palette, light to dark. Spaces count |
| `-d режим` | `floyd-steinberg`, `bayer`, `advanced` или `super` | Select a rendering algorithm for TXT, HTML or PNG |
| `-b N`, `-k N` | Яркость и контраст от −100 до 100 | Brightness and contrast from −100 to 100 |
| `-q`, `-i` | Повышение резкости и инверсия | Sharpen and invert |
| `-c` | Цветной HTML-фрагмент в TXT | Write colored HTML spans to a TXT file |
| `-h` | Полная цветная HTML-страница | Write a standalone color HTML page |
| `-u` | Цветной PNG-портрет с прозрачностью | Render a color PNG portrait with transparency |
| `-j` | Преобразует TXT в PNG | Render a TXT file as PNG |

Для JPG, JPEG, PNG, BMP, TIF и TIFF по умолчанию создаётся `ascii_имя.txt` рядом с оригиналом. В пошаговом меню выбирайте варианты по номеру. Enter на шаге с подсказкой в квадратных скобках принимает значение по умолчанию. Путь с пробелами можно вводить целиком. Режимы `-h` и `-u` взаимоисключающие. Оба уже включают цвет. Параметр `-p` заменяет и встроенную палитру `super`. В режиме `advanced` каждый блок 8×8 после масштабирования даёт один символ, неполные блоки по краям сохраняются.

For JPG, JPEG, PNG, BMP, TIF and TIFF the default output is `ascii_name.txt` next to the input. In the interactive wizard, choose options by number and press Enter to use the displayed default. Both `-h` and `-u` include color and are mutually exclusive. A custom palette overrides the built-in `super` palette. The `advanced` mode emits one character per scaled 8×8 block, including partial edge blocks.

Для TXT доступны только `-j` и `-o`. Без `-j` программа копирует исходные байты, сохраняя кодировку. Существующий результат заменяется после успешной записи. Коды возврата — `0` при успехе или выходе из меню, `1` при ошибке преобразования или ввода-вывода и `2` при ошибке параметров.

TXT accepts only `-j` and `-o`. Without `-j`, the file is copied byte for byte. Existing output is replaced after a successful write. Exit codes are `0` for success or interactive exit, `1` for conversion or I/O errors, and `2` for invalid command-line arguments.

## Видео, веб-камера и дополнительные режимы / Video, webcam and extended modes

```powershell
dotnet run --project ASCIIPhotoConverter -- "clip.mp4" --video --braille --fps 24 -o "art.mp4"
dotnet run --project ASCIIPhotoConverter -- "animation.gif" --gif --preset retro
dotnet run --project ASCIIPhotoConverter -- --list-cameras
dotnet run -c Release --project ASCIIPhotoConverter -- --camera
dotnet run --project ASCIIPhotoConverter -- "photo.jpg" --ansi --preset cyberpunk
dotnet run --project ASCIIPhotoConverter -- "photo.jpg" --svg --auto-palette --font Consolas
dotnet run --project ASCIIPhotoConverter -- --batch "photos" --svg --jobs 4 -o "art"
dotnet run --project ASCIIPhotoConverter -- "clip.mp4" --gpu --jobs 4
```

- Видео, GIF, веб-камера и `--gpu` требуют актуальные [FFmpeg и FFprobe для Windows](https://ffmpeg.org/download.html#build-windows). Программа использует `ASCII_FFMPEG_DIR`, файлы рядом с приложением, папку `ASCIIPhotoConverter/.tools/ffmpeg` или `PATH` в этом порядке.
- Видеофайлы по умолчанию преобразуются в MP4 (H.264 с исходным звуком), а GIF — в зацикленный GIF без звука. `--video` и `--gif` выбирают формат. Частота вывода берётся из исходника с округлением до целого или задаётся через `--fps` (1–60). При повышении FPS `--interpolate auto` строит промежуточные кадры по движению. `--interpolate duplicate` повторяет кадры, а `--interpolate motion` принудительно включает интерполяцию движения. Для MP4 дорожки MP3, ALAC, AC-3 и E-AC-3 копируются. Остальные декодируются с учётом исходных временных меток и заново кодируются в AAC. После пяти секунд экспорт показывает проценты и примерное оставшееся время.
- `--quick` использует доступные потоки CPU, заменяет поиск движения на смешивание соседних кадров в режиме `auto` и ускоряет кодирование H.264. `--speed fast|balanced|quality` позволяет отдельно выбрать профиль H.264.
- `--camera` автоматически выбирает первую камеру DirectShow и включает цветной Braille. Чтобы выбрать другую, укажите её имя из списка `--list-cameras`. Камера открывается в отдельном полноэкранном окне Windows Terminal с профилем ASCII Camera и шрифтом 4 pt. По умолчанию камера использует до 12 потоков обработки и максимальную детализацию. `--quality 1…10` меняет размер символов в отдельном окне и размер рабочей сетки, по умолчанию 10. `--mono` включает белые символы на чёрном фоне. Для просмотра в текущем окне используйте `--in-terminal`. Предпросмотр обновляет изменившиеся участки не чаще 30 раз в секунду и центрирует кадр при изменении окна. Windows Terminal с поддержкой DEC 2026 показывает обновление целиком после получения всех изменившихся участков. `--fps` меняет лимит вывода, `--camera-size ШxВ` задаёт целевой размер кадра (1920x1080 по умолчанию). Если камера не поддерживает запрошенный режим, DirectShow открывает доступный режим, а программа подгоняет его под сетку. При задержках предпросмотр пропускает устаревшие кадры. Остановка по Ctrl+C.
- `--braille` (или `-d braille`) строит один символ по блоку 2×4 пикселя. `--auto-palette` растрирует символы выбранным шрифтом и сортирует их по площади закраски. С `-p` анализируются только указанные символы. `--font` задаёт имя шрифта для анализа, HTML, SVG и графического экспорта ASCII. Для TXT и ANSI шрифт выбирается в программе просмотра или терминале.
- `--ansi` печатает цвет RGB в терминале и сохраняет файл `.ansi`. `--svg` сохраняет масштабируемый SVG с цветом и прозрачностью символов. Формат вывода выбирается флагом, отдельно от пути `-o`.
- Для пакетной обработки передайте `--batch ПАПКА` или сам путь к существующей папке. Обрабатываются фотографии в ней, по умолчанию результаты идут в подпапку `ascii-output`. Имя результата включает исходное расширение, например `ascii_photo.jpg.svg`. Ошибка одного файла не прерывает обработку остальных, но даёт код выхода 1.
- `--jobs N` (от 1 до 256, по умолчанию 1) распараллеливает обработку файлов в пакете, а при обработке одного изображения или кадра — независимые строки фильтрации и рендеринга. Дизеринг Флойда — Стейнберга обрабатывает символы последовательно из-за переноса ошибки между строками.
- `--gpu` выполняет масштабирование на Vulkan. Нужен драйвер с поддержкой Vulkan и сборка FFmpeg с фильтром `scale_vulkan`, например [Gyan Full](https://www.gyan.dev/ffmpeg/builds/). Выбор символов и кодирование выходного видео выполняются на CPU. Если запуск GPU не удался, FFmpeg выводит причину.
- `--preset matrix|retro|cyberpunk|minimal` задаёт палитру и цвета оформления. Цветовую схему можно увидеть в ANSI, HTML, SVG, PNG-портрете или анимации. `-p` заменяет символы пресета.

Video, GIF, webcam and Vulkan scaling require current Windows builds of FFmpeg and FFprobe on PATH or in `ASCII_FFMPEG_DIR`. The examples above show each entry point. MP4 preserves audio, GIF output loops without audio, and Ctrl+C closes the webcam preview. Use `--help` for the full list of flags.

## Изучение кода / Code walkthrough

1. [Program.cs](ASCIIPhotoConverter/Program.cs) и [Cli](ASCIIPhotoConverter/Cli) принимают параметры обоих режимов и собирают [ConversionOptions](ASCIIPhotoConverter/ConversionOptions.cs).
   Both entry paths share the same parser and typed options.
2. [Converter.cs](ASCIIPhotoConverter/Converter.cs) выбирает операцию и записывает результат во временный файл рядом с целевым.
   The converter selects the operation and writes to a temporary file beside the destination.
3. [PixelBuffer.cs](ASCIIPhotoConverter/Imaging/PixelBuffer.cs) уменьшает изображение, читает строки через `LockBits` и применяет резкость, инверсию, затем яркость и контраст. Альфа-канал сохраняется.
   Scaling and row access precede the filters. RGB changes preserve alpha.
4. [AsciiArt.cs](ASCIIPhotoConverter/Rendering/AsciiArt.cs) выдаёт строки символов с цветом. [Dithering.cs](ASCIIPhotoConverter/Rendering/Dithering.cs) хранит две рабочие строки для Флойда — Стейнберга. [PatternMatcher.cs](ASCIIPhotoConverter/Rendering/PatternMatcher.cs) сравнивает суммы квадратов и прекращает подсчёт, когда шаблон уже проиграл.
   Rendering produces rows of colored symbols. Floyd–Steinberg uses two working rows. Pattern matching stops comparing a candidate once it cannot improve the best squared distance.
5. [TextExporter.cs](ASCIIPhotoConverter/Export/TextExporter.cs) пишет TXT и HTML построчно, экранируя разметку. [PngExporter.cs](ASCIIPhotoConverter/Export/PngExporter.cs) рисует текст и портреты.
   Text and HTML stream one row at a time. The PNG exporter draws both text and portraits.
6. [ASCIIPhotoConverter.Tests](ASCIIPhotoConverter.Tests) содержит тесты параметров, алгоритмов и преобразования файлов.
   The test project covers parsing, rendering and file conversions.

---

## Лицензия / License

MIT License — используйте свободно / Use freely.

---

## Полезные ресурсы / Useful Resources

- [Image-to-ASCII art converter AI tutorial](https://www.youtube.com/watch?v=ngabsn2i9L0)  
- [How to make ASCII Art in Adobe Photoshop](https://www.youtube.com/watch?v=iC0lSh4FM2g)  
- [Floyd-Steinberg Python example (Reddit)](https://www.reddit.com/r/Python/comments/saovu3/made_a_program_to_turn_images_into_ascii_art/)  
- [Console Applications in .NET](https://learn.microsoft.com/en-us/dotnet/core/tutorials/cli-console)  
- [Pattern Matching in Computer Vision](https://en.wikipedia.org/wiki/Template_matching)  
- [Unicode - Wikipedia](https://en.wikipedia.org/wiki/Unicode)
