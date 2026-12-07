using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Pr7
{
    public class InstallationOrder
    {
        public int Id { get; set; }
        public string FurnitureType { get; set; }
        public string AssignedAssembler { get; set; }
        public decimal Price { get; set; }
        public bool IsCompleted { get; set; }
    }

    public class FurnitureProductionSystem
    {
        private readonly List<InstallationOrder> _orders = new List<InstallationOrder>();
        private readonly Dictionary<string, List<int>> _assemblerSchedule = new Dictionary<string, List<int>>();
        private decimal _totalRevenue;
        private readonly object _syncLock = new object();

        public int OrdersCount => _orders.Count;
        public decimal TotalRevenue => _totalRevenue;
        public int ScheduledLinksCount => _assemblerSchedule.Values.Sum(list => list.Count);

        public void Reset()
        {
            _orders.Clear();
            _assemblerSchedule.Clear();
            _totalRevenue = 0;
        }

        // Небезпечне паралельне додавання замовлення, оновлення бюджету та зв'язування з майстром
        public void ProcessOrderUnsafe(InstallationOrder order, string assemblerName)
        {
            // Моделювання затримки під час розрахунків та перевірки списку
            int currentCount = _orders.Count;
            Thread.SpinWait(50);
            _orders.Add(order);

            decimal currentRevenue = _totalRevenue;
            Thread.SpinWait(40);
            _totalRevenue = currentRevenue + order.Price;

            // Створення зв'язку між майстром і замовленням без блокування
            if (!_assemblerSchedule.ContainsKey(assemblerName))
            {
                Thread.SpinWait(30);
                _assemblerSchedule[assemblerName] = new List<int>();
            }
            _assemblerSchedule[assemblerName].Add(order.Id);

            order.AssignedAssembler = assemblerName;
            order.IsCompleted = true;
        }

        // Потокобезпечний варіант із синхронізацією доступу до колекцій та полів
        public void ProcessOrderSafe(InstallationOrder order, string assemblerName)
        {
            lock (_syncLock)
            {
                int currentCount = _orders.Count;
                Thread.SpinWait(50);
                _orders.Add(order);

                decimal currentRevenue = _totalRevenue;
                Thread.SpinWait(40);
                _totalRevenue = currentRevenue + order.Price;

                if (!_assemblerSchedule.ContainsKey(assemblerName))
                {
                    Thread.SpinWait(30);
                    _assemblerSchedule[assemblerName] = new List<int>();
                }
                _assemblerSchedule[assemblerName].Add(order.Id);

                order.AssignedAssembler = assemblerName;
                order.IsCompleted = true;
            }
        }
    }

    internal class Program
    {
        static async Task Main(string[] args)
        {
            Console.OutputEncoding = Encoding.UTF8;

            var system = new FurnitureProductionSystem();
            string[] assemblers = { "Олексій", "Дмитро", "Юрій" };
            const int totalOrders = 60;
            const decimal orderPrice = 2500m;

            Console.WriteLine("Практична робота 7.2: Конкурентна обробка замовлень та TPL");
            Console.WriteLine($"Очікувані показники для {totalOrders} замовлень по {orderPrice} грн: загальна виручка {totalOrders * orderPrice} грн, зв'язків у графіку {totalOrders}.\n");

            // Етап 1. Запуск без синхронізації через Task Parallel Library
            int unsafeErrors = 0;
            var unsafeTasks = Enumerable.Range(1, totalOrders).Select(id => Task.Run(() =>
            {
                try
                {
                    var order = new InstallationOrder
                    {
                        Id = id,
                        FurnitureType = id % 2 == 0 ? "Кухня модульна" : "Шафа-купе",
                        Price = orderPrice
                    };
                    string assembler = assemblers[id % assemblers.Length];
                    system.ProcessOrderUnsafe(order, assembler);
                }
                catch
                {
                    Interlocked.Increment(ref unsafeErrors);
                }
            })).ToArray();

            await Task.WhenAll(unsafeTasks);

            Console.WriteLine("1. Результат БЕЗ синхронізації (демонстрація Race Condition):");
            Console.WriteLine($"Додано замовлень у список: {system.OrdersCount} з {totalOrders}");
            Console.WriteLine($"Зафіксована виручка: {system.TotalRevenue} грн (втрата оновлень)");
            Console.WriteLine($"Створено зв'язків у графіку майстрів: {system.ScheduledLinksCount}");
            Console.WriteLine($"Винятків під час одночасного запису в колекції: {unsafeErrors}\n");

            // Етап 2. Потокобезпечне виконання з використанням lock та TPL
            system.Reset();
            var safeTasks = Enumerable.Range(1, totalOrders).Select(id => Task.Run(() =>
            {
                var order = new InstallationOrder
                {
                    Id = id,
                    FurnitureType = id % 2 == 0 ? "Кухня модульна" : "Шафа-купе",
                    Price = orderPrice
                };
                string assembler = assemblers[id % assemblers.Length];
                system.ProcessOrderSafe(order, assembler);
            })).ToArray();

            await Task.WhenAll(safeTasks);

            Console.WriteLine("2. Результат ІЗ синхронізацією (lock + TPL):");
            Console.WriteLine($"Додано замовлень у список: {system.OrdersCount} з {totalOrders}");
            Console.WriteLine($"Зафіксована виручка: {system.TotalRevenue} грн");
            Console.WriteLine($"Створено зв'язків у графіку майстрів: {system.ScheduledLinksCount}\n");

            // Етап 3. Демонстрація керованого скасування задач через CancellationToken
            Console.WriteLine("3. Демонстрація скасування паралельних задач (CancellationToken):");
            system.Reset();
            using var cts = new CancellationTokenSource();

            // Автоматичне скасування через 120 мс під час пакетної обробки
            cts.CancelAfter(120);

            var cancellableTasks = new List<Task>();
            for (int i = 1; i <= 100; i++)
            {
                int orderId = i;
                cancellableTasks.Add(Task.Run(async () =>
                {
                    // Перевірка запиту на скасування перед початком роботи
                    cts.Token.ThrowIfCancellationRequested();

                    await Task.Delay(30, cts.Token);

                    var order = new InstallationOrder
                    {
                        Id = orderId,
                        FurnitureType = "Офісний стіл",
                        Price = 1500m
                    };
                    system.ProcessOrderSafe(order, assemblers[orderId % assemblers.Length]);
                }, cts.Token));
            }

            try
            {
                await Task.WhenAll(cancellableTasks);
                Console.WriteLine("Усі 100 задач успішно завершено.");
            }
            catch (OperationCanceledException)
            {
                Console.WriteLine("Операцію перервано за сигналом CancellationToken!");
                Console.WriteLine($"Встигло коректно обробитися до скасування: {system.OrdersCount} замовлень на суму {system.TotalRevenue} грн.");
            }

            Console.WriteLine("\nНатисніть будь-яку клавішу для завершення...");
            Console.ReadKey();
        }
    }
}
