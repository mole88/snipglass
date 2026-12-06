# Чеклист публикации

2 финальных шага после готовности кода и локальной сборки. Демо уже лежат в `docs/assets/demo.webp` и `docs/assets/settings.webp`.

## 1. Создать репозиторий `mole88/snipglass` и запушить `master`

```powershell
gh repo create mole88/snipglass --public --source=. --remote=origin --push
gh repo edit mole88/snipglass `
  --description "Snip any text off your screen. Offline, in one keystroke." `
  --add-topic ocr,windows,wpf,paddleocr,onnx,screenshot,snipping-tool `
  --enable-wiki=false `
  --enable-projects=false
```

В GitHub откройте **Settings → General → Social preview** и загрузите `docs/assets/social-preview.png`.

## 2. Опубликовать релиз `v1.0.0`

```powershell
git tag v1.0.0
git push origin v1.0.0
```

После пуша тега `.github/workflows/release.yml` сам прогонит тесты, соберёт и опубликует GitHub Release (`Setup.exe` и `Portable.zip` для x64 и ARM64, `.nupkg`, `releases.*.json`, `SHA256SUMS.txt`).
