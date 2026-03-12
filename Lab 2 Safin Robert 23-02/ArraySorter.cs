using System;
using System.Diagnostics;
using System.Threading;

namespace Lab_2_Safin_Robert_23_02
{
    public class ArraySorter
    {
        // Общий счётчик сравнений (разделяемый ресурс)
        private long _totalComparisons;
        private readonly object _locker = new object();

        // Для синхронизации доступа к общему массиву (задание 4)
        private readonly object _arrayLocker = new object();

        // Флаг для режима работы с общим массивом
        public bool UseSharedArray { get; set; } = false;

        // Общий массив для задания 4
        private int[] _sharedArray;

        // Делегаты и события для уведомления о завершении сортировки
        public delegate void SortCompletedHandler(int[] sortedArray, long comparisons, double elapsedMilliseconds);
        public event SortCompletedHandler BubbleSortCompleted;
        public event SortCompletedHandler QuickSortCompleted;
        public event SortCompletedHandler InsertionSortCompleted;
        public event SortCompletedHandler HeapSortCompleted;

        // Делегат и событие для отслеживания прогресса (задание 3)
        public delegate void ProgressChangedHandler(string sortName, int progress);
        public event ProgressChangedHandler ProgressChanged;

        // Свойство для доступа к общему счётчику
        public long TotalComparisons => _totalComparisons;

        // Генерация случайного массива заданного размера
        public int[] GenerateRandomArray(int size)
        {
            Random rand = new Random();
            int[] array = new int[size];
            for (int i = 0; i < size; i++)
                array[i] = rand.Next(1000); // числа от 0 до 999
            return array;
        }

        // Установка общего массива для задания 4
        public void SetSharedArray(int[] array)
        {
            lock (_arrayLocker)
            {
                _sharedArray = CopyArray(array);
            }
        }

        // Получение копии общего массива
        private int[] GetSharedArrayCopy()
        {
            lock (_arrayLocker)
            {
                return CopyArray(_sharedArray);
            }
        }

        // Копирование массива (чтобы каждый поток работал со своей копией)
        private int[] CopyArray(int[] source)
        {
            int[] copy = new int[source.Length];
            Array.Copy(source, copy, source.Length);
            return copy;
        }

        // Метод для пузырьковой сортировки с поддержкой отмены
        public void BubbleSort(int[] originalArray, CancellationToken cancellationToken = default)
        {
            int[] array;

            if (UseSharedArray)
            {
                array = GetSharedArrayCopy();
            }
            else
            {
                array = CopyArray(originalArray);
            }

            long comparisons = 0;
            var watch = Stopwatch.StartNew();
            int totalSteps = array.Length - 1;

            for (int i = 0; i < array.Length - 1; i++)
            {
                // Проверка отмены (задание 5)
                cancellationToken.ThrowIfCancellationRequested();

                for (int j = 0; j < array.Length - 1 - i; j++)
                {
                    comparisons++;
                    if (array[j] > array[j + 1])
                    {
                        if (UseSharedArray)
                        {
                            lock (_arrayLocker)
                            {
                                // Для общего массива нужно синхронизировать запись
                                int temp = array[j];
                                array[j] = array[j + 1];
                                array[j + 1] = temp;
                            }
                        }
                        else
                        {
                            int temp = array[j];
                            array[j] = array[j + 1];
                            array[j + 1] = temp;
                        }
                    }
                }

                // Отправка прогресса (задание 3)
                int progress = (int)((i + 1) * 100.0 / totalSteps);
                ProgressChanged?.Invoke("Пузырьковая", progress);
            }

            watch.Stop();

            lock (_locker)
            {
                _totalComparisons += comparisons;
            }

            BubbleSortCompleted?.Invoke(array, comparisons, watch.Elapsed.TotalMilliseconds);
        }

        // Метод для быстрой сортировки с поддержкой отмены и прогресса
        public void QuickSort(int[] originalArray, CancellationToken cancellationToken = default)
        {
            int[] array;

            if (UseSharedArray)
            {
                array = GetSharedArrayCopy();
            }
            else
            {
                array = CopyArray(originalArray);
            }

            long comparisons = 0;
            var watch = Stopwatch.StartNew();
            int totalProgress = 0;

            QuickSortRecursive(array, 0, array.Length - 1, ref comparisons, ref totalProgress, array.Length, cancellationToken);

            watch.Stop();

            lock (_locker)
            {
                _totalComparisons += comparisons;
            }

            QuickSortCompleted?.Invoke(array, comparisons, watch.Elapsed.TotalMilliseconds);
        }

        private void QuickSortRecursive(int[] arr, int left, int right, ref long comparisons, ref int totalProgress, int totalLength, CancellationToken cancellationToken)
        {
            if (left < right)
            {
                // Проверка отмены
                cancellationToken.ThrowIfCancellationRequested();

                int pivotIndex = Partition(arr, left, right, ref comparisons, cancellationToken);

                // Обновление прогресса
                totalProgress++;
                int progress = (int)(totalProgress * 100.0 / totalLength);
                ProgressChanged?.Invoke("Быстрая", Math.Min(progress, 99));

                QuickSortRecursive(arr, left, pivotIndex - 1, ref comparisons, ref totalProgress, totalLength, cancellationToken);
                QuickSortRecursive(arr, pivotIndex + 1, right, ref comparisons, ref totalProgress, totalLength, cancellationToken);
            }
        }

        private int Partition(int[] arr, int left, int right, ref long comparisons, CancellationToken cancellationToken)
        {
            int pivot = arr[right];
            int i = left - 1;
            for (int j = left; j < right; j++)
            {
                // Проверка отмены на каждой итерации
                cancellationToken.ThrowIfCancellationRequested();

                comparisons++;
                if (arr[j] < pivot)
                {
                    i++;

                    if (UseSharedArray)
                    {
                        lock (_arrayLocker)
                        {
                            int temp = arr[i];
                            arr[i] = arr[j];
                            arr[j] = temp;
                        }
                    }
                    else
                    {
                        int temp = arr[i];
                        arr[i] = arr[j];
                        arr[j] = temp;
                    }
                }
            }

            if (UseSharedArray)
            {
                lock (_arrayLocker)
                {
                    int temp1 = arr[i + 1];
                    arr[i + 1] = arr[right];
                    arr[right] = temp1;
                }
            }
            else
            {
                int temp1 = arr[i + 1];
                arr[i + 1] = arr[right];
                arr[right] = temp1;
            }

            return i + 1;
        }

        // Метод для сортировки вставками с поддержкой отмены и прогресса
        public void InsertionSort(int[] originalArray, CancellationToken cancellationToken = default)
        {
            int[] array;

            if (UseSharedArray)
            {
                array = GetSharedArrayCopy();
            }
            else
            {
                array = CopyArray(originalArray);
            }

            long comparisons = 0;
            var watch = Stopwatch.StartNew();

            for (int i = 1; i < array.Length; i++)
            {
                // Проверка отмены
                cancellationToken.ThrowIfCancellationRequested();

                int key = array[i];
                int j = i - 1;
                while (j >= 0 && array[j] > key)
                {
                    comparisons++;

                    if (UseSharedArray)
                    {
                        lock (_arrayLocker)
                        {
                            array[j + 1] = array[j];
                        }
                    }
                    else
                    {
                        array[j + 1] = array[j];
                    }
                    j--;
                }
                comparisons++; // учёт последнего сравнения, когда условие не выполнено

                if (UseSharedArray)
                {
                    lock (_arrayLocker)
                    {
                        array[j + 1] = key;
                    }
                }
                else
                {
                    array[j + 1] = key;
                }

                // Отправка прогресса
                int progress = (int)(i * 100.0 / array.Length);
                ProgressChanged?.Invoke("Вставками", progress);
            }

            watch.Stop();

            lock (_locker)
            {
                _totalComparisons += comparisons;
            }

            InsertionSortCompleted?.Invoke(array, comparisons, watch.Elapsed.TotalMilliseconds);
        }

        // Метод для пирамидальной сортировки с поддержкой отмены и прогресса
        public void HeapSort(int[] originalArray, CancellationToken cancellationToken = default)
        {
            int[] array;

            if (UseSharedArray)
            {
                array = GetSharedArrayCopy();
            }
            else
            {
                array = CopyArray(originalArray);
            }

            long comparisons = 0;
            var watch = Stopwatch.StartNew();

            int n = array.Length;

            // Построение кучи
            for (int i = n / 2 - 1; i >= 0; i--)
            {
                cancellationToken.ThrowIfCancellationRequested();
                Heapify(array, n, i, ref comparisons, cancellationToken);
            }

            // Один за другим извлекаем элементы из кучи
            for (int i = n - 1; i >= 0; i--)
            {
                cancellationToken.ThrowIfCancellationRequested();

                // Перемещаем текущий корень в конец
                if (UseSharedArray)
                {
                    lock (_arrayLocker)
                    {
                        int temp = array[0];
                        array[0] = array[i];
                        array[i] = temp;
                    }
                }
                else
                {
                    int temp = array[0];
                    array[0] = array[i];
                    array[i] = temp;
                }

                // Вызываем heapify на уменьшенной куче
                Heapify(array, i, 0, ref comparisons, cancellationToken);

                // Отправка прогресса
                int progress = (int)((n - i) * 100.0 / n);
                ProgressChanged?.Invoke("Пирамидальная", progress);
            }

            watch.Stop();

            lock (_locker)
            {
                _totalComparisons += comparisons;
            }

            HeapSortCompleted?.Invoke(array, comparisons, watch.Elapsed.TotalMilliseconds);
        }

        private void Heapify(int[] arr, int n, int i, ref long comparisons, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            int largest = i;
            int left = 2 * i + 1;
            int right = 2 * i + 2;

            if (left < n)
            {
                comparisons++;
                if (arr[left] > arr[largest])
                {
                    largest = left;
                }
            }

            if (right < n)
            {
                comparisons++;
                if (arr[right] > arr[largest])
                {
                    largest = right;
                }
            }

            if (largest != i)
            {
                if (UseSharedArray)
                {
                    lock (_arrayLocker)
                    {
                        int swap = arr[i];
                        arr[i] = arr[largest];
                        arr[largest] = swap;
                    }
                }
                else
                {
                    int swap = arr[i];
                    arr[i] = arr[largest];
                    arr[largest] = swap;
                }

                Heapify(arr, n, largest, ref comparisons, cancellationToken);
            }
        }
    }
}