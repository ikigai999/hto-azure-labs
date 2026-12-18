# MenuPhotoProcessing — Лабораторная работа №4

Azure Function (**.NET 10, isolated worker**) с Blob Storage Trigger: каждый файл, загруженный в контейнер
`menu-photos-input`, уменьшается до ширины ≤ 800 px, перекодируется в JPEG (качество 75)
и сохраняется в `menu-photos-compressed` под тем же именем.

Проект рассчитан на Visual Studio Community 2026 и .NET SDK 10.

| Файл | Назначение |
|---|---|
| `MenuPhotoCompressor.cs` | Сама функция: `[BlobTrigger]` + `[BlobOutput]` |
| `ImageCompressor.cs` | Логика сжатия (ImageSharp) |
| `Program.cs` | Хост изолированного воркера |
| `host.json`, `local.settings.json` | Настройки |

> ImageSharp зафиксирован на версии 3.1.12: версии 3.2+ и 4.x без платной лицензии Six Labors
> не собираются в Release/Publish. Предупреждения NuGet об уязвимостях этой версии касаются
> специально испорченных картинок; для лабораторной это не важно.

---

## 0. Что установить (один раз)

1. **Компонент «Azure development» в Visual Studio**: Visual Studio Installer → «Изменить» у
   Visual Studio Community 2026 → поставить галочку «Разработка для Azure» (Azure development) → «Изменить».
   В нём есть шаблоны Azure Functions, Core Tools для запуска по F5 и эмулятор хранилища Azurite.
2. **Azure CLI** (для команд ниже; можно обойтись порталом):
   ```powershell
   winget install --id Microsoft.AzureCLI -e
   ```
   После установки откройте **новое** окно PowerShell.
3. **Azure Storage Explorer** (удобно загружать и смотреть файлы, необязательно):
   ```powershell
   winget install --id Microsoft.Azure.StorageExplorer -e
   ```

---

## 1. Создать ресурсы в Azure

Везде замените `<суффикс>` на что-то своё (только строчные латинские буквы и цифры,
например ваши инициалы + цифры), т.к. имена должны быть уникальны во всём Azure.

```powershell
az login
az group create -n rg-lab4 -l polandcentral
az storage account create -n photostorage<суффикс> -g rg-lab4 -l polandcentral --sku Standard_LRS
$conn = az storage account show-connection-string -n photostorage<суффикс> -g rg-lab4 --query connectionString -o tsv
az storage container create -n menu-photos-input      --connection-string $conn
az storage container create -n menu-photos-compressed --connection-string $conn
```

**Через портал** (то же самое): portal.azure.com → «Учетные записи хранения» → «Создать»
(группа ресурсов `rg-lab4`, регион Poland Central, Standard, LRS) → в созданном аккаунте
«Хранилище данных → Контейнеры» → создать `menu-photos-input` и `menu-photos-compressed` →
«Безопасность и сеть → Ключи доступа» → скопировать «Строку подключения».

> Если подписка (например, Azure for Students) не разрешает Poland Central, используйте `westeurope`.

---

## 2. Запуск локально (Visual Studio)

В проекте две функции с одинаковой логикой:

| Функция | Триггер | Где работает |
|---|---|---|
| `MenuPhotoCompressor` | Blob Trigger через Event Grid (секунды) | в облаке; локально отключена через `AzureWebJobs.MenuPhotoCompressor.Disabled=true` в `local.settings.json` |
| `MenuPhotoCompressorLocal` | обычный Blob Trigger (сканирование контейнера) | локально; в облаке отключена через параметр приложения `AzureWebJobs.MenuPhotoCompressorLocal.Disabled=true` |

1. В `local.settings.json` в `AzureWebJobsStorage` должна быть строка подключения к хранилищу из шага 1.
   Для работы без облака можно поставить `"UseDevelopmentStorage=true"` (эмулятор Azurite).
2. Откройте `MenuPhotoProcessing.sln` и нажмите **F5**. Нужен компонент Visual Studio «Разработка для Azure».
   В консоли появится `MenuPhotoCompressorLocal: blobTrigger` и `Function MenuPhotoCompressor is disabled.`
3. При первом запуске локальная функция обработает все файлы, которые уже лежат во входном контейнере. Так и должно быть.
4. Загрузите картинку во входной контейнер:
   ```powershell
   az storage blob upload -c menu-photos-input -f .\menu.jpg -n menu.jpg --connection-string $conn
   ```
   (или через Storage Explorer / портал — кнопка «Отправить» в контейнере).
5. В консоли появятся строки «Отримано новий файл…» и «Стиснення файлу … завершено».
6. Сравните размеры:
   ```powershell
   az storage blob list -c menu-photos-input      --connection-string $conn --query "[].{name:name,bytes:properties.contentLength}" -o table
   az storage blob list -c menu-photos-compressed --connection-string $conn --query "[].{name:name,bytes:properties.contentLength}" -o table
   ```

> Для локального запуска из командной строки вместо F5: `npm i -g azure-functions-core-tools@4`, затем `func start` в папке проекта.

---

## 3. Размещение (хостинг) в Azure

### Вариант А — Visual Studio (как в методичке)
1. ПКМ по проекту → **Publish** → Azure → **Azure Function App (Windows)** → войти в аккаунт.
2. «Создать новый» Function App: уникальное имя, группа `rg-lab4`, план **Consumption**,
   регион Poland Central, хранилище — `photostorage<суффикс>`. Стек выбирается автоматически (.NET 10 Isolated).
3. Нажать **Publish** и дождаться окончания.

### Вариант Б — Azure CLI
```powershell
az functionapp create -n menu-photo-func-<суффикс> -g rg-lab4 `
  --storage-account photostorage<суффикс> --consumption-plan-location polandcentral `
  --runtime dotnet-isolated --runtime-version 10 --functions-version 4 --os-type Windows

dotnet publish -c Release -o publish
Compress-Archive -Path .\publish\* -DestinationPath .\deploy.zip -Force
az functionapp deployment source config-zip -g rg-lab4 -n menu-photo-func-<суффикс> --src .\deploy.zip
```

Если Function App создан с тем же storage-аккаунтом, где лежат контейнеры, параметр
`AzureWebJobsStorage` уже указывает на него. Если хранилище другое — портал → Function App →
«Параметры → Переменные среды» → задать `AzureWebJobsStorage` = строка подключения хранилища с контейнерами.

---

## 4. Проверка в облаке

1. Загрузите фото в `menu-photos-input` (см. шаг 2.4).
2. Подождите 1–2 минуты (Blob Trigger на плане Consumption срабатывает с задержкой, особенно после «холодного старта»).
3. Портал → Function App → функция `MenuPhotoCompressor` → вкладка **Monitor** (Мониторинг) — журнал вызовов и логи.
4. Проверьте, что в `menu-photos-compressed` появился файл, и сравните размеры (команды из шага 2.6).

Если файл не появился: проверьте `AzureWebJobsStorage` в переменных среды Function App и ошибки во вкладке Monitor.

---

## 5. Удалить всё после сдачи

```powershell
az group delete -n rg-lab4 --yes
```

---

## Event Grid (быстрый триггер)

Триггер работает в режиме `Source = BlobTriggerSource.EventGrid`: хранилище само отправляет событие
`BlobCreated` через Event Grid, и функция срабатывает за секунды. При обычном сканировании контейнера
на плане Consumption задержка была 4–10 минут.

Развёрнутая конфигурация:
- Function App `menu-photo-func-ikigq` (Consumption, Windows, .NET 10 isolated), группа `rg-lab4`;
- подписка Event Grid `menu-photos-created` на хранилище `lab4ikigq`:
  - событие `Microsoft.Storage.BlobCreated`, фильтр `/blobServices/default/containers/menu-photos-input/`;
  - конечная точка `https://menu-photo-func-ikigq.azurewebsites.net/runtime/webhooks/blobs?functionName=Host.Functions.MenuPhotoCompressor&code=<системный ключ blobs_extension>`.

Подписку можно увидеть в портале: `lab4ikigq` → «События».

> Event Grid не может достучаться до localhost, поэтому при запуске по F5 работает отдельная функция
> `MenuPhotoCompressorLocal` с обычным триггером (см. раздел 2).

> Если вызываете `az` из PowerShell с URL, где есть `&`, `az.cmd` обрежет строку.
> Используйте `& "C:\Program Files\Microsoft SDKs\Azure\CLI2\python.exe" -IBm azure.cli ...`.

## Результаты проверки
- В облаке через Event Grid: `eventgrid-test.png` 456 КБ → 106 КБ, результат через ~4 с после загрузки.
- Только логика сжатия: сгенерированная картинка 3000×2000 PNG, 8994 KB → 800×533 JPEG, 22 KB.
- Функция целиком, локально с настоящим хранилищем: `menu-test3.png` 456 231 байт → 106 496 байт.

> Входной blob передаётся в функцию как `byte[]`. С параметром типа `Stream` хост падал с ошибкой
> `Cannot convert input parameter 'inputBlob' to type 'System.IO.Stream'`.
