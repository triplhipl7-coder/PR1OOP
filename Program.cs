using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;

namespace FurnitureThreadingDemo
{
    internal class Program
    {
        static void Main(string[] args)
        {
            Console.OutputEncoding = Encoding.UTF8;

            const int initialStock = 500;
            const int threadsCount = 10;
            const int operationsPerThread = 10;
            const int hingesPerOrder = 10;

            Console.WriteLine("=== Демонстрація конкурентного доступу до складу фурнітури ===");
            Console.WriteLine($"Початковий запас петель: {initialStock} шт.");
            Console.WriteLine($"Очікуваний результат при коректній роботі: залишок 0 шт., виконано 50 замовлень.\n");

            // 1. Запуск БЕЗ синхронізації
            var unsafeWarehouse = new FurnitureWarehouse(initialStock);
            RunSimulation(threadsCount, operationsPerThread, () =>
            {
                unsafeWarehouse.TakeHingesUnsafe(hingesPerOrder);
            });

            Console.WriteLine("[1. БЕЗ СИНХРОНІЗАЦІЇ (Race Condition)]");
            Console.WriteLine($"Фактичний залишок петель: {unsafeWarehouse.HingesStock} шт. (неконсистентні дані)");
            Console.WriteLine($"Зафіксовано виконаних замовлень: {unsafeWarehouse.ProcessedOrdersCount} (втрата оновлень)\n");

            // 2. Запуск ІЗ синхронізацією
            var safeWarehouse = new FurnitureWarehouse(initialStock);
            RunSimulation(threadsCount, operationsPerThread, () =>
            {
                safeWarehouse.TakeHingesSafe(hingesPerOrder);
            });

            Console.WriteLine("[2. ІЗ СИНХРОНІЗАЦІЄЮ (lock)]");
            Console.WriteLine($"Фактичний залишок петель: {safeWarehouse.HingesStock} шт.");
            Console.WriteLine($"Зафіксовано виконаних замовлень: {safeWarehouse.ProcessedOrdersCount}");

            Console.WriteLine("\nНатисніть будь-яку клавішу для завершення...");
            Console.ReadKey();
        }

        private static void RunSimulation(int threadsCount, int operationsPerThread, Action workAction)
        {
            var tasks = new List<Task>();

            for (int i = 0; i < threadsCount; i++)
            {
                tasks.Add(Task.Run(() =>
                {
                    for (int j = 0; j < operationsPerThread; j++)
                    {
                        workAction();
                    }
                }));
            }

            Task.WaitAll(tasks.ToArray());
        }
    }
}
