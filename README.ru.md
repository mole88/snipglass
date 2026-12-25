<div align="center">

<img src="docs/assets/logo.png" width="88" alt="">

# Snipglass

Любой текст с экрана —<br>
офлайн, одним сочетанием клавиш.

[Скачать для Windows](https://github.com/mole88/snipglass/releases/latest) &nbsp;·&nbsp; [English](README.md)

<br>

<img src="docs/assets/demo-ru.webp" width="820" alt="Выделение заголовка на афише и копирование распознанного текста по Enter">

</div>

<br>

Нажмите <kbd>Win</kbd> <kbd>Shift</kbd> <kbd>Q</kbd>, выделите текст, нажмите <kbd>Enter</kbd>. Он уже в буфере обмена.

- **Приватно.** Распознавание идёт локально на вашем компьютере. Без аккаунта и телеметрии.
- **Много языков.** Русский, английский, европейские (DE, FR, ES, PT, IT, PL, TR…), китайский, японский и корейский из коробки — даже вперемешку с английским, без языковых пакетов. Интерфейс на 9 языках.
- **Незаметно.** Живёт в трее и в простое работает в режиме эффективности Windows.

## Светлая и тёмная темы

Когда вы перемещаете окно, фон за стеклом меняется вместе с ним. В настройках можно отрегулировать прозрачность и выбрать светлую, тёмную или системную тему.

<p align="center">
  <img src="docs/assets/settings-ru.webp" width="740" alt="Окно с текстом движется на фоне горы Фудзи при смене темы"><br>
  <a href="docs/assets/light-ru.png">Светлая тема</a> &nbsp;·&nbsp; <a href="docs/assets/dark-ru.png">Тёмная тема</a>
</p>

## Установка

[Скачайте](https://github.com/mole88/snipglass/releases/latest) `Snipglass-win-x64-Setup.exe`. Устанавливается только для вашего пользователя и обновляется с GitHub Releases.
Нужна полностью офлайн-версия без установки — возьмите `Snipglass-win-x64-Portable.zip` (сборки для ARM64 также есть на странице релизов).

Windows 10 1809 и новее, x64 или ARM64.

## Управление

| | |
|---|---|
| <kbd>Win</kbd> <kbd>Shift</kbd> <kbd>Q</kbd> | Выделить область |
| <kbd>Enter</kbd> | Скопировать и закрыть |
| <kbd>Shift</kbd> <kbd>Enter</kbd> | Новая строка |
| <kbd>Esc</kbd> | Закрыть без копирования |

Клик по значку в трее — захват, правый клик — настройки.
Нужна другая письменность (арабская, греческая, хинди, тайская…)? Snipglass также подхватывает любые языки распознавания Windows (OCR), установленные на компьютере.

<br>

<sub>[Лицензия MIT](LICENSE) · Распознавание: [PaddleOCR](https://github.com/PaddlePaddle/PaddleOCR) PP-OCRv5 на ONNX Runtime · [Сторонние компоненты](THIRD-PARTY-NOTICES.md) · [Сборка из исходников](CONTRIBUTING.md)</sub>
