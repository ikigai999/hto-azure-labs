// Файл: MenuPhotoCompressor.cs
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;

namespace MenuPhotoProcessing
{
    public class MenuPhotoCompressor
    {
        private readonly ILogger<MenuPhotoCompressor> _logger;

        public MenuPhotoCompressor(ILogger<MenuPhotoCompressor> logger)
        {
            _logger = logger;
        }

        // ХМАРНА функція.
        // [BlobTrigger] — контейнер-джерело подій, {name} — назва завантаженого файлу.
        // Source = EventGrid: сховище саме надсилає подію BlobCreated через Event Grid,
        // тому функція спрацьовує за секунди, а не після періодичного сканування контейнера.
        // [BlobOutput] — контейнер, куди записується результат (повернене значення).
        // Локально вимкнена параметром AzureWebJobs.MenuPhotoCompressor.Disabled у local.settings.json.
        [Function("MenuPhotoCompressor")]
        [BlobOutput("menu-photos-compressed/{name}", Connection = "AzureWebJobsStorage")]
        public Task<byte[]> Run(
            [BlobTrigger("menu-photos-input/{name}", Source = BlobTriggerSource.EventGrid, Connection = "AzureWebJobsStorage")] byte[] inputBlob,
            string name)
            => CompressAsync(inputBlob, name);

        // ЛОКАЛЬНА функція (F5): класичний Blob Trigger зі скануванням контейнера,
        // бо Event Grid не може надіслати подію на localhost.
        // У хмарі вимкнена параметром AzureWebJobs.MenuPhotoCompressorLocal.Disabled = true.
        [Function("MenuPhotoCompressorLocal")]
        [BlobOutput("menu-photos-compressed/{name}", Connection = "AzureWebJobsStorage")]
        public Task<byte[]> RunLocal(
            [BlobTrigger("menu-photos-input/{name}", Connection = "AzureWebJobsStorage")] byte[] inputBlob,
            string name)
            => CompressAsync(inputBlob, name);

        private async Task<byte[]> CompressAsync(byte[] inputBlob, string name)
        {
            // Вміст blob приходить як масив байтів; для ImageSharp обгортаємо його в потік
            _logger.LogInformation("Отримано новий файл для обробки: {Name} ({Size} байт)",
                name, inputBlob.Length);

            using var inputStream = new MemoryStream(inputBlob);
            byte[] result = await ImageCompressor.CompressAsync(inputStream);

            // Якщо фото вже маленьке й добре стиснуте, повторне кодування може дати більший файл.
            // У такому разі зберігаємо оригінал, щоб результат ніколи не був більшим за вхідний файл.
            if (result.Length >= inputBlob.Length)
            {
                _logger.LogInformation("Файл {Name} вже оптимальний ({Size} байт), зберігається без змін",
                    name, inputBlob.Length);
                return inputBlob;
            }

            _logger.LogInformation("Стиснення файлу {Name} завершено успішно. Новий розмір: {Size} байт",
                name, result.Length);

            return result;
        }
    }
}
