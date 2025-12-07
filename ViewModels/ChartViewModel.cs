using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using LiveChartsCore;
using LiveChartsCore.Defaults;
using LiveChartsCore.SkiaSharpView;
using LiveChartsCore.SkiaSharpView.Drawing;
using LiveChartsCore.SkiaSharpView.Extensions;
using WPF8ModbusRTUDemo.Services;
using SkiaSharp;
using LiveChartsCore.SkiaSharpView.Painting;
using LiveChartsCore.SkiaSharpView.VisualElements;
using LiveChartsCore.VisualElements;

namespace WPF8ModbusRTUDemo.ViewModels
{
    internal partial class ChartViewModel:BindableBase
    {

        public  ChartViewModel(ModbusRtuService modbusService)
        {
            _modbusService = modbusService;
            _semiFinishedProductValues = new ObservableCollection<int>();
            _finishedProductValues = new ObservableCollection<int>();
            _partValues = new ObservableCollection<int>();
            // 初始化图表数据容器
            // 我们创建一个由 double 组成的集合，用来存温度值
            _values = new ObservableCollection<double>();

            // 配置 Series (线条)
            Series = new[]
            {
                new LineSeries<double>
                {
                    Values = _values, // 绑定数据源
                    Fill = null, // 不需要填充颜色
                    GeometrySize = 5, // 数据点的大小
                    LineSmoothness = 0, // 0=折线，1=平滑曲线
                    Name = "温度", // 图例名字
                    
                }
            };

            SeriesBar = new ISeries[]
            {
                new ColumnSeries<int>
                {
                    Name = "半成品",
                    Values = _semiFinishedProductValues,
                    Fill = new SolidColorPaint
                    {
                        Color = SKColors.Red
                    },
                    MaxBarWidth = 50
                },
                new ColumnSeries<int>
                {
                    Name = "成品",
                    Values = _finishedProductValues,
                    Fill = new SolidColorPaint
                    {
                        Color = SKColors.Aqua
                    },
                    MaxBarWidth = 50
                },
                new ColumnSeries<int>
                {
                    Name = "零件",
                    Values = _partValues,
                    Fill = new SolidColorPaint
                    {
                        Color = SKColors.Chartreuse
                    },
                    MaxBarWidth = 50
                },
            };

            SeriesLine = new[]
            {
                new LineSeries<int>
                {
                    Values = _semiFinishedProductValues,
                    Fill = null,
                    GeometrySize = 3,
                    LineSmoothness = 0,
                    Name = "成品",
                    
                },
                new LineSeries<int>
                {
                    Values = _finishedProductValues,
                    Fill = null,
                    GeometrySize = 3,
                    LineSmoothness = 0,
                    Name = "半成品"
                },
                new LineSeries<int>
                {
                    Values = _partValues,
                    Fill = null,
                    GeometrySize = 3,
                    LineSmoothness = 0,
                    Name = "零件"
                }
            };
            var sectionsOuter = 130;
            var sectionsWidth = 30;
            SeriesAngG = GaugeGenerator.BuildAngularGaugeSections(
                new GaugeItem(60, s => SetStyle(sectionsOuter, sectionsWidth, s)),
                new GaugeItem(30, s => SetStyle(sectionsOuter, sectionsWidth, s)),
                new GaugeItem(10, s => SetStyle(sectionsOuter, sectionsWidth, s))
            );
            AngGValues = new NeedleVisual
            {
                Value = 65
            };
            VisualElements = new VisualElement<SkiaSharpDrawingContext>[]
            {
                new AngularTicksVisual
                {
                    LabelsSize = 16,
                    LabelsOuterOffset = 15,
                    OuterOffset = 65,
                    TicksLength = 20
                },
                AngGValues
            };
            Needle = AngGValues;
            SeriesPie = new[]
            {
                new PieSeries<int>
                {
                    Values = _semiFinishedProductValues,
                    Name = "半成品"
                },
                new PieSeries<int>
                {
                    Values = _finishedProductValues,
                    Name = "成品"
                },
                new PieSeries<int>
                {
                    Values = _partValues,
                    Name = "零件"
                }
            };
            LegendTextPaint = new SolidColorPaint
            {
                SKTypeface = SKTypeface.FromFamilyName("宋体"),
                Color = SKColors.Black
            };
        }
        /// <summary>
        /// 连接和执行报文
        /// </summary>
        private readonly ModbusRtuService _modbusService;

        private CancellationTokenSource _cts;

        /// <summary>
        /// 图表属性
        /// </summary>
        private readonly ObservableCollection<double> _values;
        private readonly ObservableCollection<int> _semiFinishedProductValues;
        private readonly ObservableCollection<int> _finishedProductValues;
        private readonly ObservableCollection<int> _partValues;
        private NeedleVisual _angGValues;

        public NeedleVisual AngGValues
        {
            get => _angGValues;
            set
            {
                _angGValues = value;
                this.RaisePropertyChanged("AngGValues");
            }
        }

        private readonly ObservableCollection<int> _pieValues;

        /// <summary>
        /// 温度盘表
        /// </summary>
        /// <param name="sectionsOuter"></param>
        /// <param name="sectionsWidth"></param>
        /// <param name="series"></param>
        private static void SetStyle(double sectionsOuter, double sectionsWidth, PieSeries<ObservableValue> series)
        {
            series.OuterRadiusOffset = sectionsOuter;
            series.MaxRadialColumnWidth = sectionsWidth;
        }

        /// <summary>
        /// 界面绑定的 Series 集合
        /// </summary>
        public ISeries[] Series { get; set; }
        public ISeries[] SeriesBar { get; set; }
        public ISeries[] SeriesLine { get; set; }
        public IEnumerable<ISeries> SeriesAngG { get; set; }
        public ISeries[] SeriesPie { get; set; }

        public Axis[] XAxes { get; set; } =
        {
            new Axis
            {
                Labeler = value => value.ToString("N0"), // 格式化显示
                Name = "采样点",

                //指定绘制“轴标题”的画笔和字体
                NamePaint = new SolidColorPaint
                {
                    Color = SKColors.Black, // 字体颜色
                    // 关键点：指定字体为 "Microsoft YaHei" (微软雅黑)
                    SKTypeface = SKTypeface.FromFamilyName("Microsoft YaHei")
                },

                // 指定轴标签（刻度文本）使用中文字体
                LabelsPaint = new SolidColorPaint
                {
                    Color = SKColors.Black,
                    SKTypeface = SKTypeface.FromFamilyName("Microsoft YaHei")
                }
            }
        };

        public Axis[] XAxesBar { get; set; } = new Axis[]
        {
            new Axis
            {
                Labels = ["半成品(个)", "成品(个)", "零件(个)"], // X轴标签文本
                LabelsRotation = 0, // 标签旋转角度（0=水平，避免文字重叠时可设为45/90）
                SeparatorsPaint = new SolidColorPaint
                {
                    Color = SKColors.Coral,//就是几个柱状之间的分割线颜色
                }, // X轴分隔线颜色（浅灰）
                SeparatorsAtCenter = false, // 分隔线是否对齐条形中心（false=对齐标签）
                TicksPaint = new SolidColorPaint(new SKColor(35, 35, 35)), // X轴刻度线颜色（深灰）
                TicksAtCenter = true, // 刻度线是否对齐条形中心（true=让刻度与条形对应）
                // 关键：强制显示所有 X 轴标签（默认会自动优化隐藏部分标签）
                ForceStepToMin = true, // 强制使用“最小步长”
                MinStep = 1, // 最小步长=1（X轴标签间隔为1，即显示所有3个标签）
                NamePaint = new SolidColorPaint
                {
                    Color = new SKColor(255, 255, 255),
                    SKTypeface = SKTypeface.FromFamilyName("宋体")
                },
                LabelsPaint = new SolidColorPaint
                {
                    Color = SKColors.DarkRed,
                    SKTypeface = SKTypeface.FromFamilyName("宋体")
                }
            }
        };

        public SolidColorPaint LegendTextPaint { get; set; }


        private IEnumerable<VisualElement<SkiaSharpDrawingContext>> _visualElements;
        /// <summary>
        /// 刻度线样式
        /// </summary>
        public IEnumerable<VisualElement<SkiaSharpDrawingContext>> VisualElements
        {
            get => _visualElements;
            set => SetProperty(ref _visualElements, value);
        }

        private NeedleVisual _needle;

        public NeedleVisual Needle
        {
            get => _needle;
            set
            {
                _needle = value;
                this.RaisePropertyChanged("Needle");
            }
        }

        public void DoRandomChange(ushort num)
        {
            // 简单的随机数逻辑
            var random = new Random();
            if (num < 70)
                Needle.Value = (int)(num * random.NextDouble()) + 5;
            if (num is > 70 and < 1000)
                Needle.Value = (int)(num / 10.0 * random.NextDouble()) + 5;
            Needle.Value = num * random.Next(25, 100);

        }

        /// <summary>
        /// 监控控制逻辑
        /// </summary>
        private bool _isMonitoring;
        public bool IsMonitoring
        {
            get => _isMonitoring;
            set
            {
                _isMonitoring = value;
                RaisePropertyChanged();
                RaisePropertyChanged(nameof(BtnContent));
            }
        }

        public string BtnContent => IsMonitoring ? "停止监控" : "开始监控";

        public SolidColorPaint TooltipTextPaint { get; set; } = new SolidColorPaint
        {
            Color = SKColors.Black, // 字体颜色（提示框背景通常是白的，所以字用黑的）
            SKTypeface = SKTypeface.FromFamilyName("Microsoft YaHei") // 关键：设置中文字体
        };

        private string _message;

        public string Message
        {
            get => _message;
            set
            {
                _message = value;
                this.RaisePropertyChanged("Message");
            }
        }

        public ICommand ToggleMonitorCommand => new RelayCommand(() =>
        {
            if (IsMonitoring) StopMonitor();
            else StartMonitor();
        });

        private void StartMonitor()
        {
            if (!_modbusService.IsOpen)
            {
                Message = "串口未连接，请先在主窗口连接！";
                return;
            }

            IsMonitoring = true;
            Message = "监控中...";
            _cts = new CancellationTokenSource();

            Task.Run(async () =>
            {
                try
                {
                    while (!_cts.Token.IsCancellationRequested)
                    {
                        // 1. 读取数据 (假设读从站1，地址0，读1个)
                        // 注意：这里根据你的实际需求修改 SlaveId 和 Address
                        ushort[] data = await _modbusService.ReadHoldingRegistersAsync(1, 0, 1);

                        ushort[] data2 = await _modbusService.ReadHoldingRegistersAsync(1, 1, 1);
                        ushort[] data3 = await _modbusService.ReadHoldingRegistersAsync(1, 2, 1);
                        ushort[] data4 = await _modbusService.ReadHoldingRegistersAsync(1, 3, 1);

                        // 2. 更新图表
                        // 注意！LiveCharts2 对多线程支持很好，但为了安全，还是建议用 Invoke 切回 UI 线程
                        // 或者是 LiveCharts 提供的 Lock 同步机制。这里用简单的 Dispatcher。
                        System.Windows.Application.Current.Dispatcher.Invoke(() =>
                        {
                            // 添加新数据
                            _values.Add(data[0]);
                            if (_semiFinishedProductValues.Count > 0)
                                _semiFinishedProductValues[0] = (int)data2[0];

                            if (_finishedProductValues.Count > 0)
                                _finishedProductValues[0] = (int)data3[0];

                            if (_partValues.Count > 0)
                                _partValues[0] = (int)data4[0];
                            DoRandomChange(data[0]);
                            // 只保留最近 50 个点，防止内存无限增长
                            if (_values.Count > 50) _values.RemoveAt(0);
                        });
                        // 3. 采样间隔 500ms
                        await Task.Delay(750, _cts.Token);
                    }
                }
                catch (TaskCanceledException)
                {
                    // 任务被取消，正常退出
                }
                catch (Exception ex)
                {
                    Message = $"读取出错:{ex.Message}";
                    StopMonitor();
                }
            });
        }

        private void StopMonitor()
        {
            _cts.Cancel();
            IsMonitoring = false;
            Message = "已停止";
        }
    }
}
