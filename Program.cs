using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Pr8
{
    public class ProjectSpecification
    {
        public string OrderNumber { get; set; }
        public string ClientName { get; set; }
        public string Material { get; set; }
        public int SheetsCount { get; set; }
        public decimal EstimatedCost { get; set; }
    }

    public class AsyncFurnitureService
    {
        // 1. Асинхронна імітація запиту актуальної ціни плити у постачальника
        public async Task<decimal> FetchMaterialPriceAsync(string materialName, CancellationToken token)
        {
            Console.WriteLine($"[API-запит] Отримання прайсу для матеріалу '{materialName}'...");

            // Імітація мережевої затримки з підтримкою скасування
            await Task.Delay(900, token);

            if (string.IsNullOrWhiteSpace(materialName))
            {
                throw new ArgumentException("Назва матеріалу не може бути порожньою під час запиту ціни.");
            }

            if (materialName.Contains("Невідомий"))
            {
                throw new InvalidOperationException($"Матеріал '{materialName}' відсутній у каталозі постачальника.");
            }

            return materialName.Contains("Egger") ? 2150m : 1780m;
        }

        // 2. Асинхронний запис та читання файлу специфікації замовлення
        public async Task<string> SaveAndReadSpecificationAsync(
            ProjectSpecification spec,
            string filePath,
            CancellationToken token)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"Замовлення: {spec.OrderNumber}");
            sb.AppendLine($"Клієнт: {spec.ClientName}");
            sb.AppendLine($"Матеріал: {spec.Material} ({spec.SheetsCount} листів)");
            sb.AppendLine($"Загальна вартість: {spec.EstimatedCost} грн");
            sb.AppendLine($"Дата формування: {DateTime.Now:dd.MM.yyyy HH:mm:ss}");

            Console.WriteLine($"[Файл] Асинхронний запис специфікації у '{Path.GetFileName(filePath)}'...");
            await File.WriteAllTextAsync(filePath, sb.ToString(), Encoding.UTF8, token);

            // Невелика затримка для демонстрації неблокуючого очікування
            await Task.Delay(500, token);

            Console.WriteLine($"[Файл] Асинхронне читання збереженого звіту...");
            string content = await File.ReadAllTextAsync(filePath, Encoding.UTF8, token);
            return content;
        }

        // 3. Асинхронне формування зведеного фінансового звіту за кількома проєктами
        public async Task<string> GenerateSummaryReportAsync(
            IEnumerable<ProjectSpecification> specs,
            CancellationToken token)
        {
            decimal totalSum = 0;
            int totalSheets = 0;

            foreach (var item in specs)
            {
                token.ThrowIfCancellationRequested();
                await Task.Delay(400, token);
                totalSum += item.EstimatedCost;
                totalSheets += item.SheetsCount;
            }

            return $"Зведений звіт: оброблено проєктів - {specs.Count()}, використано листів - {totalSheets}, сума - {totalSum} грн.";
        }
    }

    internal class Program
    {
        static async Task Main(string[] args)
        {
            Console.OutputEncoding = Encoding.UTF8;
            var service = new AsyncFurnitureService();
            string reportFilePath = Path.Combine(AppContext.BaseDirectory, "order_spec_8_2.txt");

            Console.WriteLine("Практична робота 8.2: Асинхронні операції (async/await) та CancellationToken\n");

            // Сценарій 1: Неблокуюче виконання запиту ціни, запису та читання файлу
            Console.WriteLine("1. Демонстрація неблокуючого виконання та роботи з файлом:");
            using (var ctsNormal = new CancellationTokenSource())
            {
                try
                {
                    string material = "ЛДСП Egger 18мм Білий";
                    Task<decimal> priceTask = service.FetchMaterialPriceAsync(material, ctsNormal.Token);

                    // Поки виконується асинхронний запит, головний потік не заблокований
                    while (!priceTask.IsCompleted)
                    {
                        Console.WriteLine("   [Головний потік] Виконуються фонові перевірки інтерфейсу, потік вільний...");
                        await Task.Delay(350);
                    }

                    decimal sheetPrice = await priceTask;
                    var spec = new ProjectSpecification
                    {
                        OrderNumber = "ORD-2026-08",
                        ClientName = "Офіс на Солом'янці",
                        Material = material,
                        SheetsCount = 6,
                        EstimatedCost = sheetPrice * 6
                    };

                    string savedText = await service.SaveAndReadSpecificationAsync(spec, reportFilePath, ctsNormal.Token);
                    Console.WriteLine("\nВміст прочитаного файлу специфікації:");
                    Console.WriteLine(savedText.Trim());
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Помилка під час виконання сценарію 1: {ex.Message}");
                }
            }

            // Сценарій 2: Коректна обробка винятків в асинхронному методі
            Console.WriteLine("\n2. Демонстрація обробки винятків в асинхронному методі:");
            try
            {
                await service.FetchMaterialPriceAsync("Невідомий пластик HPL", CancellationToken.None);
            }
            catch (InvalidOperationException ex)
            {
                Console.WriteLine($"[Перехоплено виняток] {ex.GetType().Name}: {ex.Message}");
            }

            // Сценарій 3: Скасування тривалої асинхронної операції через CancellationToken
            Console.WriteLine("\n3. Демонстрація скасування асинхронного звіту через CancellationToken:");
            var batchSpecs = new List<ProjectSpecification>
            {
                new ProjectSpecification { OrderNumber = "01", SheetsCount = 4, EstimatedCost = 8600m },
                new ProjectSpecification { OrderNumber = "02", SheetsCount = 8, EstimatedCost = 17200m },
                new ProjectSpecification { OrderNumber = "03", SheetsCount = 5, EstimatedCost = 10750m },
                new ProjectSpecification { OrderNumber = "04", SheetsCount = 10, EstimatedCost = 21500m }
            };

            using (var ctsCancel = new CancellationTokenSource())
            {
                // Задаємо скасування через 650 мс (встигне обробитися лише частина записів)
                ctsCancel.CancelAfter(650);

                try
                {
                    string summary = await service.GenerateSummaryReportAsync(batchSpecs, ctsCancel.Token);
                    Console.WriteLine(summary);
                }
                catch (OperationCanceledException)
                {
                    Console.WriteLine("[Скасовано] Формування зведеного звіту успішно перервано за сигналом CancellationToken.");
                }
            }

            Console.WriteLine("\nНатисніть будь-яку клавішу для завершення...");
            Console.ReadKey();
        }
    }
}
