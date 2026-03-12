using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;
using System.Threading;
using System.Windows;
using System.Collections.Generic;

namespace Lab_2_Safin_Robert_23_02
{
    public partial class MainViewModel : ObservableObject
    {
        private readonly ArraySorter _sorter;
        private readonly SynchronizationContext _uiContext;
        private int[] _originalArray;

        // Для управления потоками и отмены (задание 5)
        private List<Thread> _activeThreads = new List<Thread>();
        private CancellationTokenSource _cancellationTokenSource;
        private readonly object _cancelLocker = new object();

        // Наблюдаемые свойства
        [ObservableProperty]
        private int _arraySize = 1000;

        [ObservableProperty]
        private string _originalArrayString;

        [ObservableProperty]
        private string _bubbleSortResult;

        [ObservableProperty]
        private string _quickSortResult;

        [ObservableProperty]
        private string _insertionSortResult;

        [ObservableProperty]
        private string _heapSortResult;

        [ObservableProperty]
        private string _totalComparisons = "Общее число сравнений: 0";

        [ObservableProperty]
        private bool _canGenerate = true;

        // Для задания 2: выбор количества потоков
        [ObservableProperty]
        private int _maxThreads = 4;

        [ObservableProperty]
        private string _threadCountInfo;

        // Для задания 3: прогресс сортировок
        [ObservableProperty]
        private int _bubbleSortProgress;

        [ObservableProperty]
        private int _quickSortProgress;

        [ObservableProperty]
        private int _insertionSortProgress;

        [ObservableProperty]
        private int _heapSortProgress;

        // Для задания 4: режим работы с общим массивом
        [ObservableProperty]
        private bool _useSharedArray;

        [ObservableProperty]
        private string _sharedArrayWarning = "Внимание: работа с общим массивом может привести к некорректным результатам!";

        public MainViewModel()
        {
            _sorter = new ArraySorter();
            _uiContext = SynchronizationContext.Current ?? new SynchronizationContext();

            // Подписка на события завершения сортировки
            _sorter.BubbleSortCompleted += OnBubbleSortCompleted;
            _sorter.QuickSortCompleted += OnQuickSortCompleted;
            _sorter.InsertionSortCompleted += OnInsertionSortCompleted;
            _sorter.HeapSortCompleted += OnHeapSortCompleted;

            // Подписка на события прогресса
            _sorter.ProgressChanged += OnProgressChanged;

            UpdateThreadCountInfo();

            // Инициализируем CancellationTokenSource
            _cancellationTokenSource = new CancellationTokenSource();
        }

        // Команда генерации массива
        [RelayCommand(CanExecute = nameof(CanGenerateArray))]
        private void GenerateArray()
        {
            // При генерации нового массива создаём новый CancellationTokenSource
            lock (_cancelLocker)
            {
                _cancellationTokenSource?.Dispose();
                _cancellationTokenSource = new CancellationTokenSource();
            }

            _originalArray = _sorter.GenerateRandomArray(ArraySize);

            // Устанавливаем общий массив для режима shared
            _sorter.SetSharedArray(_originalArray);

            // Отображаем первые 20 элементов
            OriginalArrayString = "Исходный массив: " + string.Join(", ", _originalArray, 0, Math.Min(20, _originalArray.Length)) + (ArraySize > 20 ? "..." : "");

            // Сбрасываем предыдущие результаты и прогресс
            BubbleSortResult = "";
            QuickSortResult = "";
            InsertionSortResult = "";
            HeapSortResult = "";
            TotalComparisons = "Общее число сравнений: 0";

            BubbleSortProgress = 0;
            QuickSortProgress = 0;
            InsertionSortProgress = 0;
            HeapSortProgress = 0;

            // Очищаем список активных потоков
            _activeThreads.Clear();

            // Обновляем состояние команд сортировок
            BubbleSortCommand.NotifyCanExecuteChanged();
            QuickSortCommand.NotifyCanExecuteChanged();
            InsertionSortCommand.NotifyCanExecuteChanged();
            HeapSortCommand.NotifyCanExecuteChanged();

            // Обновляем состояние команды отмены
            CancelAllCommand.NotifyCanExecuteChanged();
        }

        private bool CanGenerateArray() => CanGenerate;

        // Команда для обновления информации о потоках
        [RelayCommand]
        private void UpdateThreadCount()
        {
            UpdateThreadCountInfo();
            ThreadPool.SetMaxThreads(MaxThreads, MaxThreads);
        }

        private void UpdateThreadCountInfo()
        {
            ThreadCountInfo = $"Максимальное количество потоков: {MaxThreads}";
        }

        // Команда для прерывания всех потоков
        private bool CanCancelAll()
        {
            return _activeThreads.Count > 0;
        }

        [RelayCommand(CanExecute = nameof(CanCancelAll))]
        private void CancelAll()
        {
            // Отменяем все операции через единый CancellationToken
            lock (_cancelLocker)
            {
                if (_cancellationTokenSource != null && !_cancellationTokenSource.IsCancellationRequested)
                {
                    _cancellationTokenSource.Cancel();
                }
            }

            // Обновляем результаты для всех сортировок, которые были в процессе
            if (BubbleSortResult == "Сортируется...")
            {
                BubbleSortResult = "Пузырьковая: отменена";
                BubbleSortProgress = 0;
            }
            if (QuickSortResult == "Сортируется...")
            {
                QuickSortResult = "Быстрая: отменена";
                QuickSortProgress = 0;
            }
            if (InsertionSortResult == "Сортируется...")
            {
                InsertionSortResult = "Вставками: отменена";
                InsertionSortProgress = 0;
            }
            if (HeapSortResult == "Сортируется...")
            {
                HeapSortResult = "Пирамидальная: отменена";
                HeapSortProgress = 0;
            }

            // Очищаем список активных потоков
            _activeThreads.Clear();

            // Обновляем состояние команд
            BubbleSortCommand.NotifyCanExecuteChanged();
            QuickSortCommand.NotifyCanExecuteChanged();
            InsertionSortCommand.NotifyCanExecuteChanged();
            HeapSortCommand.NotifyCanExecuteChanged();

            // Обновляем состояние команды отмены
            CancelAllCommand.NotifyCanExecuteChanged();
        }

        // Получение токена отмены (единый для всех сортировок)
        private CancellationToken GetCancellationToken()
        {
            lock (_cancelLocker)
            {
                return _cancellationTokenSource?.Token ?? CancellationToken.None;
            }
        }

        // Пузырьковая сортировка
        private bool CanSortBubble() => _originalArray != null && BubbleSortResult != "Сортируется...";

        [RelayCommand(CanExecute = nameof(CanSortBubble))]
        private void BubbleSort()
        {
            BubbleSortResult = "Сортируется...";
            BubbleSortProgress = 0;
            BubbleSortCommand.NotifyCanExecuteChanged();
            CancelAllCommand.NotifyCanExecuteChanged();

            _sorter.UseSharedArray = UseSharedArray;

            var token = GetCancellationToken();

            Thread thread = new Thread(() =>
            {
                try
                {
                    _sorter.BubbleSort(_originalArray, token);
                }
                catch (OperationCanceledException)
                {
                    // Сортировка была отменена - обновим UI
                    _uiContext.Post(_ =>
                    {
                        if (BubbleSortResult == "Сортируется...")
                        {
                            BubbleSortResult = "Пузырьковая: отменена";
                            BubbleSortProgress = 0;
                        }
                    }, null);
                }
                catch (Exception ex)
                {
                    _uiContext.Post(_ =>
                    {
                        BubbleSortResult = $"Пузырьковая: ошибка - {ex.Message}";
                    }, null);
                }
                finally
                {
                    _uiContext.Post(_ =>
                    {
                        _activeThreads.RemoveAll(t => !t.IsAlive);
                        CancelAllCommand.NotifyCanExecuteChanged();
                    }, null);
                }
            });

            _activeThreads.Add(thread);
            CancelAllCommand.NotifyCanExecuteChanged();
            thread.Start();
        }

        // Быстрая сортировка
        private bool CanSortQuick() => _originalArray != null && QuickSortResult != "Сортируется...";

        [RelayCommand(CanExecute = nameof(CanSortQuick))]
        private void QuickSort()
        {
            QuickSortResult = "Сортируется...";
            QuickSortProgress = 0;
            QuickSortCommand.NotifyCanExecuteChanged();
            CancelAllCommand.NotifyCanExecuteChanged();

            _sorter.UseSharedArray = UseSharedArray;

            var token = GetCancellationToken();

            Thread thread = new Thread(() =>
            {
                try
                {
                    _sorter.QuickSort(_originalArray, token);
                }
                catch (OperationCanceledException)
                {
                    _uiContext.Post(_ =>
                    {
                        if (QuickSortResult == "Сортируется...")
                        {
                            QuickSortResult = "Быстрая: отменена";
                            QuickSortProgress = 0;
                        }
                    }, null);
                }
                catch (Exception ex)
                {
                    _uiContext.Post(_ =>
                    {
                        QuickSortResult = $"Быстрая: ошибка - {ex.Message}";
                    }, null);
                }
                finally
                {
                    _uiContext.Post(_ =>
                    {
                        _activeThreads.RemoveAll(t => !t.IsAlive);
                        CancelAllCommand.NotifyCanExecuteChanged();
                    }, null);
                }
            });

            _activeThreads.Add(thread);
            CancelAllCommand.NotifyCanExecuteChanged();
            thread.Start();
        }

        // Сортировка вставками
        private bool CanSortInsertion() => _originalArray != null && InsertionSortResult != "Сортируется...";

        [RelayCommand(CanExecute = nameof(CanSortInsertion))]
        private void InsertionSort()
        {
            InsertionSortResult = "Сортируется...";
            InsertionSortProgress = 0;
            InsertionSortCommand.NotifyCanExecuteChanged();
            CancelAllCommand.NotifyCanExecuteChanged();

            _sorter.UseSharedArray = UseSharedArray;

            var token = GetCancellationToken();

            Thread thread = new Thread(() =>
            {
                try
                {
                    _sorter.InsertionSort(_originalArray, token);
                }
                catch (OperationCanceledException)
                {
                    _uiContext.Post(_ =>
                    {
                        if (InsertionSortResult == "Сортируется...")
                        {
                            InsertionSortResult = "Вставками: отменена";
                            InsertionSortProgress = 0;
                        }
                    }, null);
                }
                catch (Exception ex)
                {
                    _uiContext.Post(_ =>
                    {
                        InsertionSortResult = $"Вставками: ошибка - {ex.Message}";
                    }, null);
                }
                finally
                {
                    _uiContext.Post(_ =>
                    {
                        _activeThreads.RemoveAll(t => !t.IsAlive);
                        CancelAllCommand.NotifyCanExecuteChanged();
                    }, null);
                }
            });

            _activeThreads.Add(thread);
            CancelAllCommand.NotifyCanExecuteChanged();
            thread.Start();
        }

        // Пирамидальная сортировка
        private bool CanSortHeap() => _originalArray != null && HeapSortResult != "Сортируется...";

        [RelayCommand(CanExecute = nameof(CanSortHeap))]
        private void HeapSort()
        {
            HeapSortResult = "Сортируется...";
            HeapSortProgress = 0;
            HeapSortCommand.NotifyCanExecuteChanged();
            CancelAllCommand.NotifyCanExecuteChanged();

            _sorter.UseSharedArray = UseSharedArray;

            var token = GetCancellationToken();

            Thread thread = new Thread(() =>
            {
                try
                {
                    _sorter.HeapSort(_originalArray, token);
                }
                catch (OperationCanceledException)
                {
                    _uiContext.Post(_ =>
                    {
                        if (HeapSortResult == "Сортируется...")
                        {
                            HeapSortResult = "Пирамидальная: отменена";
                            HeapSortProgress = 0;
                        }
                    }, null);
                }
                catch (Exception ex)
                {
                    _uiContext.Post(_ =>
                    {
                        HeapSortResult = $"Пирамидальная: ошибка - {ex.Message}";
                    }, null);
                }
                finally
                {
                    _uiContext.Post(_ =>
                    {
                        _activeThreads.RemoveAll(t => !t.IsAlive);
                        CancelAllCommand.NotifyCanExecuteChanged();
                    }, null);
                }
            });

            _activeThreads.Add(thread);
            CancelAllCommand.NotifyCanExecuteChanged();
            thread.Start();
        }

        // Обработчики событий завершения сортировки
        private void OnBubbleSortCompleted(int[] sortedArray, long comparisons, double elapsedMs)
        {
            _uiContext.Post(_ =>
            {
                // Проверяем, не была ли сортировка отменена
                if (BubbleSortResult == "Сортируется...")
                {
                    BubbleSortResult = $"Пузырьковая: {FormatArray(sortedArray)}, время: {elapsedMs:F2} мс, сравнений: {comparisons}";
                    BubbleSortProgress = 100;
                    UpdateTotalComparisons();
                }
                BubbleSortCommand.NotifyCanExecuteChanged();

                _activeThreads.RemoveAll(t => !t.IsAlive);
                CancelAllCommand.NotifyCanExecuteChanged();
            }, null);
        }

        private void OnQuickSortCompleted(int[] sortedArray, long comparisons, double elapsedMs)
        {
            _uiContext.Post(_ =>
            {
                if (QuickSortResult == "Сортируется...")
                {
                    QuickSortResult = $"Быстрая: {FormatArray(sortedArray)}, время: {elapsedMs:F2} мс, сравнений: {comparisons}";
                    QuickSortProgress = 100;
                    UpdateTotalComparisons();
                }
                QuickSortCommand.NotifyCanExecuteChanged();

                _activeThreads.RemoveAll(t => !t.IsAlive);
                CancelAllCommand.NotifyCanExecuteChanged();
            }, null);
        }

        private void OnInsertionSortCompleted(int[] sortedArray, long comparisons, double elapsedMs)
        {
            _uiContext.Post(_ =>
            {
                if (InsertionSortResult == "Сортируется...")
                {
                    InsertionSortResult = $"Вставками: {FormatArray(sortedArray)}, время: {elapsedMs:F2} мс, сравнений: {comparisons}";
                    InsertionSortProgress = 100;
                    UpdateTotalComparisons();
                }
                InsertionSortCommand.NotifyCanExecuteChanged();

                _activeThreads.RemoveAll(t => !t.IsAlive);
                CancelAllCommand.NotifyCanExecuteChanged();
            }, null);
        }

        private void OnHeapSortCompleted(int[] sortedArray, long comparisons, double elapsedMs)
        {
            _uiContext.Post(_ =>
            {
                if (HeapSortResult == "Сортируется...")
                {
                    HeapSortResult = $"Пирамидальная: {FormatArray(sortedArray)}, время: {elapsedMs:F2} мс, сравнений: {comparisons}";
                    HeapSortProgress = 100;
                    UpdateTotalComparisons();
                }
                HeapSortCommand.NotifyCanExecuteChanged();

                _activeThreads.RemoveAll(t => !t.IsAlive);
                CancelAllCommand.NotifyCanExecuteChanged();
            }, null);
        }

        // Обработчик событий прогресса
        private void OnProgressChanged(string sortName, int progress)
        {
            _uiContext.Post(_ =>
            {
                // Обновляем прогресс только если сортировка ещё выполняется
                switch (sortName)
                {
                    case "Пузырьковая":
                        if (BubbleSortResult == "Сортируется...")
                            BubbleSortProgress = progress;
                        break;
                    case "Быстрая":
                        if (QuickSortResult == "Сортируется...")
                            QuickSortProgress = progress;
                        break;
                    case "Вставками":
                        if (InsertionSortResult == "Сортируется...")
                            InsertionSortProgress = progress;
                        break;
                    case "Пирамидальная":
                        if (HeapSortResult == "Сортируется...")
                            HeapSortProgress = progress;
                        break;
                }
            }, null);
        }

        private void UpdateTotalComparisons()
        {
            TotalComparisons = $"Общее число сравнений: {_sorter.TotalComparisons}";
        }

        private string FormatArray(int[] arr)
        {
            if (arr.Length <= 10)
                return string.Join(", ", arr);
            else
                return string.Join(", ", arr, 0, 5) + "...";
        }
    }
}   