# Чеклист публикации

3 финальных шага после готовности кода и локальной сборки.

## 1. Записать демо

Запустите приложение с английским интерфейсом (независимо от языка Windows):

```powershell
.\src\Snipglass\bin\Release\net10.0-windows10.0.19041.0\win-x64\Snipglass.exe --lang en
```

- Спокойные светлые/тёмные обои без лишнего шума, ширина 820–880 px, размер < 2 МБ на файл.
- Сохраните как `docs/assets/demo-light.webp` и `docs/assets/demo-dark.webp`.

## 2. Создать репозиторий `mole88/snipglass` и запушить `master`

```powershell
git add -A
git commit -m "Release v1.0.0"

gh repo create mole88/snipglass --public --source=. --remote=origin --push
gh repo edit mole88/snipglass `
  --description "Snip any text off your screen. Offline, in one keystroke." `
  --add-topic ocr,windows,wpf,paddleocr,onnx,screenshot,snipping-tool `
  --enable-wiki=false `
  --enable-projects=false
```

В GitHub откройте **Settings → General → Social preview** и загрузите `docs/assets/social-preview.png`.

## 3. Опубликовать релиз `v1.0.0`

```powershell
git tag v1.0.0
git push origin v1.0.0
```

После пуша тега `.github/workflows/release.yml` сам прогонит тесты, соберёт и опубликует GitHub Release (`Setup.exe` и `Portable.zip` для x64 и ARM64, `.nupkg`, `releases.*.json`, `SHA256SUMS.txt`).
