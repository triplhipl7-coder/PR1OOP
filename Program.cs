using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Lb9
{
    // Модель сутності предметної області
    public class FurnitureOrder
    {
        public int Id { get; set; }
        public string Client { get; set; }
        public string Product { get; set; }
        public decimal Price { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    // Модуль 1: Валідація
    public class OrderValidator
    {
        public void Validate(FurnitureOrder order)
        {
            if (order == null)
                throw new ArgumentNullException(nameof(order), "Об'єкт замовлення не може бути порожнім.");
            if (string.IsNullOrWhiteSpace(order.Client))
                throw new ArgumentException("Не вказано замовника.");
            if (string.IsNullOrWhiteSpace(order.Product))
                throw new ArgumentException("Не вказано найменування меблів.");
            if (order.Price <= 0)
                throw new ArgumentOutOfRangeException(nameof(order.Price), "Вартість замовлення має бути більшою за 0.");
        }
    }

    // Модуль 2: Репозиторій з асинхронними операціями I/O
    public class AsyncOrderRepository
    {
        private readonly List<FurnitureOrder> _storage = new List<FurnitureOrder>();
        private readonly string _storageFilePath;

        public AsyncOrderRepository(string filePath)
        {
            _storageFilePath = filePath;
        }

        public async Task AddAsync(FurnitureOrder order, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            await Task.Delay(250, token); // Імітація асинхронного запису в БД
            _storage.Add(order);
        }

        public async Task<IReadOnlyList<FurnitureOrder>> GetAllAsync(CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            await Task.Delay(150, token);
            return _storage.AsReadOnly();
        }

        public async Task SaveBackupToFileAsync(CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            var lines = _storage.Select(o => $"{o.Id};{o.Client};{o.Product};{o.Price};{o.CreatedAt:O}");
            await File.WriteAllLinesAsync(_storageFilePath, lines, Encoding.UTF8, token);
        }
    }

    // Модуль 3: Логування та Події
    public class FileLogger
    {
        private readonly string _logPath;

        public FileLogger(string logPath)
        {
            _logPath = logPath;
        }

        public async Task LogAsync(string message)
        {
            string entry = $"[{DateTime.Now:HH:mm:ss}] {message}";
            Console.WriteLine(entry);
            await File.AppendAllTextAsync(_logPath, entry + Environment.NewLine, Encoding.UTF8);
        }
    }

    // Модуль 4: Сервіс бізнес-логіки та звітності (інтеграція всіх модулів)
    public class FurnitureOrderService
    {
        private readonly AsyncOrderRepository _repository;
        private readonly OrderValidator _validator;
        private readonly FileLogger _logger;

        // Подія сповіщення про успішне оформлення замовлення
        public event Func<FurnitureOrder, Task> OrderCreatedAsync;

        public FurnitureOrderService(AsyncOrderRepository repository, OrderValidator validator, FileLogger logger)
        {
            _repository = repository;
            _validator = validator;
            _logger = logger;
        }

        public async Task RegisterOrderAsync(FurnitureOrder order, CancellationToken token)
        {
            _validator.Validate(order);
            order.CreatedAt = DateTime.Now;

            await _repository.AddAsync(order, token);
            await _repository.SaveBackupToFileAsync(token);
            await _logger.LogAsync($"Репозиторій: збережено замовлення #{order.Id} ({order.Product}) для '{order.Client}'.");

            if (OrderCreatedAsync != null)
            {
                await OrderCreatedAsync.Invoke(order);
            }
        }

        public async Task<string> BuildFinancialReportAsync(CancellationToken token)
        {
            await _logger.LogAsync("Звітність: розпочато асинхронне формування фінансового звіту...");
            var orders = await _repository.GetAllAsync(token);

            // Імітація тривалого аналізу великого обсягу даних
            foreach (var item in orders)
            {
                token.ThrowIfCancellationRequested();
                await Task.Delay(350, token);
            }

            decimal total = orders.Sum(o => o.Price);
            return $"ЗВІТ: Усього активних замовлень: {orders.Count} | Загальна сума: {total} грн.";
        }
    }

    internal class Program
    {
        static async Task Main(string[] args)
        {
            Console.OutputEncoding = Encoding.UTF8;

            string baseDir = AppContext.BaseDirectory;
            string dbFile = Path.Combine(baseDir, "orders_db_9_1.txt");
            string logFile = Path.Combine(baseDir, "system_log_9_1.txt");

            // Очищення попередніх тестових файлів перед стартом
            if (File.Exists(dbFile)) File.Delete(dbFile);
            if (File.Exists(logFile)) File.Delete(logFile);

            var repository = new AsyncOrderRepository(dbFile);
            var validator = new OrderValidator();
            var logger = new FileLogger(logFile);
            var service = new FurnitureOrderService(repository, validator, logger);

            // Підписка на асинхронну подію системи
            service.OrderCreatedAsync += async (order) =>
            {
                await logger.LogAsync($"Подія [OrderCreated]: відправлено сповіщення монтажникам про '{order.Product}'.");
            };

            Console.WriteLine("Лабораторна робота 9.1: Інтеграція асинхронності в архітектуру проєкту\n");

            // 1. Успішне асинхронне додавання через усі модулі (валідація -> репозиторій -> файл -> лог -> подія)
            Console.WriteLine("--- Етап 1: Штатна асинхронна робота всіх модулів ---");
            using (var cts = new CancellationTokenSource())
            {
                try
                {
                    await service.RegisterOrderAsync(new FurnitureOrder { Id = 1, Client = "Тетяна (Борщагівка)", Product = "Кухня модульна ВіЯр", Price = 18500m }, cts.Token);
                    await service.RegisterOrderAsync(new FurnitureOrder { Id = 2, Client = "Офіс IT", Product = "Шафа-купе Starke 5-дверна", Price = 14200m }, cts.Token);
                    await service.RegisterOrderAsync(new FurnitureOrder { Id = 3, Client = "Андрій (Солом'янка)", Product = "Підвісна тумба під ТВ", Price = 4800m }, cts.Token);
                }
                catch (Exception ex)
                {
                    await logger.LogAsync($"Помилка: {ex.Message}");
                }
            }

            // 2. Перевірка валідації та обробки винятків в асинхронному потоці
            Console.WriteLine("\n--- Етап 2: Перевірка модуля валідації та перехоплення помилок ---");
            try
            {
                await service.RegisterOrderAsync(new FurnitureOrder { Id = 4, Client = "Невідомий", Product = "Стіл", Price = -500m }, CancellationToken.None);
            }
            catch (ArgumentOutOfRangeException ex)
            {
                await logger.LogAsync($"Валідація [Перехоплено виняток]: {ex.Message}");
            }

            // 3. Перевірка асинхронної звітності (успішне формування та скасування через CancellationToken)
            Console.WriteLine("\n--- Етап 3: Модуль звітності та скасування через CancellationToken ---");
            try
            {
                string report = await service.BuildFinancialReportAsync(CancellationToken.None);
                await logger.LogAsync(report);
            }
            catch (Exception ex)
            {
                await logger.LogAsync($"Помилка звіту: {ex.Message}");
            }

            // Демонстрація примусового скасування звіту через таймаут 400 мс
            using (var ctsCancel = new CancellationTokenSource(400))
            {
                try
                {
                    await logger.LogAsync("Спроба побудови детального звіту з лімітом часу 400 мс...");
                    string canceledReport = await service.BuildFinancialReportAsync(ctsCancel.Token);
                    Console.WriteLine(canceledReport);
                }
                catch (OperationCanceledException)
                {
                    await logger.LogAsync("Скасування [CancellationToken]: формування звіту коректно перервано, система стабільна.");
                }
            }

            Console.WriteLine("\nНатисніть будь-яку клавішу для завершення...");
            Console.ReadKey();
        }
    }
}
