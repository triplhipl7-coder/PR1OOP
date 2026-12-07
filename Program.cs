using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Lb8
{
    public class FurnitureBatchItem
    {
        public int PartId { get; set; }
        public string MaterialName { get; set; }
        public double AreaSqMeters { get; set; }
        public decimal CalculatedCost { get; set; }
        public int WorkerThreadId { get; set; }
    }

    internal class Program
    {
        static async Task Main(string[] args)
        {
            Console.OutputEncoding = Encoding.UTF8;

            var batchItems = GenerateFurnitureParts(24);
            var processedResults = new ConcurrentBag<FurnitureBatchItem>();
            int completedCount = 0;

            using var cts = new CancellationTokenSource();

            Console.WriteLine("Лабораторна робота 8.1: Пакетна паралельна обробка деталей меблів (Task + CancellationToken)");
            Console.WriteLine($"Загалом у пакеті: {batchItems.Count} позицій на розкрій та кромкування.");
            Console.WriteLine("Натисніть ENTER у будь-який момент для скасування обробки (або зачекайте 2.5 сек для авто-скасування)...\n");

            // Фонове очікування натискання клавіші користувачем для ручного скасування
            _ = Task.Run(() =>
            {
                if (Console.ReadKey(intercept: true).Key == ConsoleKey.Enter)
                {
                    Console.WriteLine("\n[Сигнал користувача] Ініційовано скасування пакетної обробки...");
                    cts.Cancel();
                }
            });

            // Резервне авто-скасування через 2.5 секунди, щоб демонстрація спрацювала навіть без натискання
            cts.CancelAfter(2500);

            var tasks = new List<Task>();

            foreach (var item in batchItems)
            {
                tasks.Add(Task.Run(async () =>
                {
                    // Перевірка токена до початку важких обчислень
                    cts.Token.ThrowIfCancellationRequested();

                    // Імітація тривалого розрахунку карти розкрою та вартості фурнітури
                    int delayMs = 350 + (item.PartId % 4) * 150;
                    await Task.Delay(delayMs, cts.Token);

                    // Повторна перевірка після очікування перед фіксацією результату
                    cts.Token.ThrowIfCancellationRequested();

                    decimal pricePerSqMeter = item.MaterialName.Contains("МДФ") ? 1450m : 980m;
                    item.CalculatedCost = Math.Round((decimal)item.AreaSqMeters * pricePerSqMeter + 120m, 2);
                    item.WorkerThreadId = Thread.CurrentThread.ManagedThreadId;

                    processedResults.Add(item);
                    int currentProgress = Interlocked.Increment(ref completedCount);

                    // Виведення проміжного результату в консоль
                    Console.WriteLine($"[Потік #{item.WorkerThreadId,2}] Оброблено деталь #{item.PartId:D2} ({item.MaterialName}, {item.AreaSqMeters} м2) -> {item.CalculatedCost} грн | Прогрес: {currentProgress}/{batchItems.Count}");
                }, cts.Token));
            }

            try
            {
                await Task.WhenAll(tasks);
                Console.WriteLine("\nУвесь пакет успішно оброблено без скасування.");
            }
            catch (OperationCanceledException)
            {
                Console.WriteLine("\n[Статус] Пакетну обробку коректно зупинено через CancellationToken. Аварійного завершення немає.");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"\n[Помилка] Непередбачений виняток: {ex.Message}");
            }

            // Підсумковий звіт за фактично виконаною частиною пакета
            var finalizedList = processedResults.OrderBy(x => x.PartId).ToList();
            decimal totalProcessedSum = finalizedList.Sum(x => x.CalculatedCost);

            Console.WriteLine("\nПідсумок пакетної обробки:");
            Console.WriteLine($"Встигло обробитися деталей: {finalizedList.Count} із {batchItems.Count}");
            Console.WriteLine($"Загальна вартість оброблених позицій: {totalProcessedSum} грн");

            Console.WriteLine("\nНатисніть будь-яку клавішу для виходу...");
            Console.ReadKey();
        }

        private static List<FurnitureBatchItem> GenerateFurnitureParts(int count)
        {
            var list = new List<FurnitureBatchItem>();
            string[] materials = { "ЛДСП Egger 18мм", "МДФ фарбований 19мм", "ЛДСП Kronospan 16мм" };

            for (int i = 1; i <= count; i++)
            {
                list.Add(new FurnitureBatchItem
                {
                    PartId = i,
                    MaterialName = materials[i % materials.Length],
                    AreaSqMeters = Math.Round(0.35 + (i % 5) * 0.22, 2)
                });
            }

            return list;
        }
    }
}
