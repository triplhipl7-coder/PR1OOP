using System;
using System.Threading;

namespace FurnitureThreadingDemo
{
    public class FurnitureWarehouse
    {
        private int _hingesStock; // Залишок петель на складі
        private int _processedOrdersCount; // Лічильник виконаних замовлень
        private readonly object _syncLock = new object(); // Об'єкт для синхронізації потоків

        public int HingesStock => _hingesStock;
        public int ProcessedOrdersCount => _processedOrdersCount;

        public FurnitureWarehouse(int initialStock)
        {
            _hingesStock = initialStock;
            _processedOrdersCount = 0;
        }

        // Варіант 1: БЕЗ синхронізації (демонстрація втрати оновлень та від'ємного залишку)
        public void TakeHingesUnsafe(int amount)
        {
            if (_hingesStock >= amount)
            {
                // Імітація затримки перевірки наявності на складі, що провокує Race Condition
                int currentStock = _hingesStock;
                Thread.SpinWait(50); 
                _hingesStock = currentStock - amount;

                int currentOrders = _processedOrdersCount;
                Thread.SpinWait(20);
                _processedOrdersCount = currentOrders + 1;
            }
        }

        // Варіант 2: З синхронізацією (потокобезпечний варіант через lock)
        public void TakeHingesSafe(int amount)
        {
            lock (_syncLock)
            {
                if (_hingesStock >= amount)
                {
                    int currentStock = _hingesStock;
                    Thread.SpinWait(50);
                    _hingesStock = currentStock - amount;

                    int currentOrders = _processedOrdersCount;
                    Thread.SpinWait(20);
                    _processedOrdersCount = currentOrders + 1;
                }
            }
        }
    }
}
