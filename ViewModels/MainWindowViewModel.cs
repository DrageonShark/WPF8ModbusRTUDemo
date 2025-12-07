using System;
using System.Collections.Generic;
using System.IO.Ports; // 必须引用
using System.Linq;
using System.Windows.Input;
using WPF8ModbusRTUDemo.Communication.Abstractions;
using WPF8ModbusRTUDemo.Communication.Implementations;
using WPF8ModbusRTUDemo.Services;
using WPF8ModbusRTUDemo.Views;

namespace WPF8ModbusRTUDemo.ViewModels
{
    public class MainWindowViewModel : BindableBase
    {
        /// <summary>
        /// 引用串口服务接口
        /// </summary>
        private readonly ISimpleSerialPortService _serialService;

        // 新增：Modbus业务服务 (原来的 _serialService 只是底层，现在用高级的)
        private ModbusRtuService _modbusService;

        public MainWindowViewModel()
        {
            // 1. 初始化服务 (这里直接new，以后可以用依赖注入)
            //_serialService = new SimpleSerialPortImp();
            _modbusService = new ModbusRtuService();
            // 2. 初始化下拉框的数据源
            InitComboDatas();

            // --- 订阅事件：当 Service 发送或接收数据时，更新界面 ---
            //_modbusService.RequestSent += (bytes) =>
            //    RequestFrameText = BitConverter.ToString(bytes).Replace("-", " ");

            //_modbusService.ResponseReceived += (bytes) =>
            //    ResponseFrameText = BitConverter.ToString(bytes).Replace("-", " ");

            _modbusService.RequestSent += OnRequestSent;
            _modbusService.ResponseReceived += OnResponseReceived;

            // 3. 设置默认显示的提示信息
            StatusMessage = "请配置串口参数并连接";
        }

        // 用来控制后台任务停止的令牌
        private CancellationTokenSource _cts;

        #region --- 下拉框数据源 (ItemsSource) ---

        public string[] PortNameList { get; set; } // 串口列表
        public int[] BaudRateList { get; set; }    // 波特率列表
        public Parity[] ParityList { get; set; }   // 校验位列表
        public int[] DataBitsList { get; set; }    // 数据位列表
        public StopBits[] StopBitsList { get; set; } // 停止位列表

        #endregion

        #region --- 选中的项 (SelectedItem) ---

        private string _selectedPortName;
        public string SelectedPortName
        {
            get => _selectedPortName;
            set { _selectedPortName = value; RaisePropertyChanged(); }
        }

        private int _selectedBaudRate;
        public int SelectedBaudRate
        {
            get => _selectedBaudRate;
            set { _selectedBaudRate = value; RaisePropertyChanged(); }
        }

        private Parity _selectedParity;
        public Parity SelectedParity
        {
            get => _selectedParity;
            set { _selectedParity = value; RaisePropertyChanged(); }
        }

        private int _selectedDataBits;
        public int SelectedDataBits
        {
            get => _selectedDataBits;
            set { _selectedDataBits = value; RaisePropertyChanged(); }
        }

        private StopBits _selectedStopBits;
        public StopBits SelectedStopBits
        {
            get => _selectedStopBits;
            set { _selectedStopBits = value; RaisePropertyChanged(); }
        }

        #endregion

        #region --- 界面状态 ---

        private string _statusMessage;
        public string StatusMessage
        {
            get => _statusMessage;
            set { _statusMessage = value; RaisePropertyChanged(); }
        }

        private bool _isConnected;
        public bool IsConnected
        {
            get => _isConnected;
            set
            {
                _isConnected = value;
                RaisePropertyChanged();
                // 还可以通知按钮显示的文字变化 (连接/断开)
                RaisePropertyChanged(nameof(ButtonContent));
            }
        }

        // 按钮上显示的字
        public string ButtonContent => IsConnected ? "断开连接" : "打开连接";

        #endregion

        #region --- 读写参数绑定的属性 ---

        public List<FunctionCodeItem> FunctionCodeList { get; set; }

        private FunctionCodeItem _selectedFunctionCode;

        public FunctionCodeItem SelectedFunctionCode
        {
            get => _selectedFunctionCode;
            set
            {
                _selectedFunctionCode = value;
                this.RaisePropertyChanged("SelectedFunctionCode");
            }
        }

        private int _slaveId = 1;// 从站地址默认1
        public int SlaveId
        {
            get => _slaveId;
            set
            {
                _slaveId = value;
                this.RaisePropertyChanged("SlaveId");
            }
        }

        private int _startAddress = 0;

        public int StartAddress
        {
            get => _startAddress;
            set
            {
                _startAddress = value;
                this.RaisePropertyChanged("StartAddress");
            }
        }


        private int _quantity = 1;

        public int Quantity
        {
            get => _quantity;
            set
            {
                _quantity = value;
                this.RaisePropertyChanged("Quantity");
            }
        }

        /// <summary>
        /// 写入的值
        /// </summary>
        private string _valueStr;

        public string ValueStr
        {
            get => _valueStr;
            set
            {
                _valueStr = value;
                this.RaisePropertyChanged("ValueStr");
            }
        }

        /// <summary>
        /// 读取结果
        /// </summary>
        private string _resultStr;

        public string ResultStr
        {
            get => _resultStr;
            set
            {
                _resultStr = value;
                this.RaisePropertyChanged("ResultStr");
            }
        }

        /// <summary>
        /// 报文显示
        /// </summary>
        ///
        private string _requestFrameText;

        public string RequestFrameText
        {
            get => _requestFrameText;
            set
            {
                _requestFrameText = value;
                this.RaisePropertyChanged("RequestFrameText");
            }
        }

        private string _responseFrameText;

        public string ResponseFrameText
        {
            get => _responseFrameText;
            set
            {
                _responseFrameText = value;
                this.RaisePropertyChanged("ResponseFrameText");
            }
        }

        // --- 自动轮询相关属性 ---
        private bool _isAutoReading;
        public bool IsAutoReading
        {
            get => _isAutoReading;
            set
            {
                _isAutoReading = value;
                RaisePropertyChanged();
                // 按钮文字变化
                RaisePropertyChanged(nameof(AutoReadButtonContent));
            }
        }

        #endregion

        #region --- 命令 ---


        public string AutoReadButtonContent => IsAutoReading ? "停止监控" : "开始监控";

        public ICommand OpenConnectionCommand => new RelayCommand(() =>
        {
            try
            {
                if (IsConnected)
                {
                    // 如果已经连接，则执行断开逻辑
                    _modbusService.CloseSerial();
                    IsConnected = false;
                    StatusMessage = "已断开连接";
                }
                else
                {
                    // 如果未连接，则执行连接逻辑
                    if (string.IsNullOrEmpty(SelectedPortName))
                    {
                        StatusMessage = "❌ 错误：请选择一个串口！";
                        return;
                    }

                    StatusMessage = $"正在打开 {SelectedPortName} ...";

                    _modbusService.OpenSerial(SelectedPortName, SelectedBaudRate, SelectedDataBits, SelectedParity, SelectedStopBits);

                    IsConnected = true;
                    StatusMessage = $"✅ 串口 {SelectedPortName} 已打开";
                }
            }
            catch (Exception ex)
            {
                IsConnected = false;
                StatusMessage = $"❌ 连接错误: {ex.Message}";
            }
        });

        #endregion

        // --- 核心：执行读写命令 ---
        public ICommand ExecuteCommand => new RelayCommand(async () =>
        {
            if (!IsConnected) { StatusMessage = "请先连接串口！"; return; }

            try
            {
                StatusMessage = "正在执行...";
                ushort[] result = null;
                bool[] resultBools = null;
                ushort resultStr;
                // 根据选中的功能码，执行不同逻辑
                switch (SelectedFunctionCode.Code)
                {
                    case 0x01:
                        resultBools = await _modbusService.ReadCoilAsync(
                            (byte)SlaveId, (ushort)StartAddress, (ushort)Quantity);
                        // 显示结果 (把数组转成字符串，逗号隔开)
                        ResultStr = string.Join(",", resultBools);
                        StatusMessage = "✅ 读取线圈成功";
                        break;
                    case 0x02:
                        resultBools = await _modbusService.ReadDiscreteInputAsync(
                            (byte)SlaveId, (ushort)StartAddress, (ushort)Quantity);
                        // 显示结果 (把数组转成字符串，逗号隔开)
                        ResultStr = string.Join(",", resultBools);
                        StatusMessage = "✅ 读取离散输入成功";
                        break;
                    case 0x03:
                        result = await _modbusService.ReadHoldingRegistersAsync(
                            (byte)SlaveId, (ushort)StartAddress, (ushort)Quantity);
                        // 显示结果 (把数组转成字符串，逗号隔开)  
                        ResultStr = string.Join(",", result);
                        StatusMessage = "✅ 读取成功";
                        break;
                    case 0x04:
                        result = await _modbusService.ReadInputRegisterAsync(
                            (byte)SlaveId, (ushort)StartAddress, (ushort)Quantity);
                        // 显示结果 (把数组转成字符串，逗号隔开)
                        ResultStr = string.Join(",", result);
                        StatusMessage = "✅ 读取成功";
                        break;
                    case 0x05:
                        
                        if (bool.TryParse(ValueStr, out var b))
                        {
                            await _modbusService.WritSingleCoilAsync((byte)SlaveId, (ushort)StartAddress, b);
                            StatusMessage = "✅ 写入成功";
                        }
                        else if(int.Parse(ValueStr.Trim()) == 0)
                        {
                            await _modbusService.WritSingleCoilAsync((byte)SlaveId, (ushort)StartAddress, false);
                            StatusMessage = "✅ 写入成功";
                        }
                        else if(int.Parse(ValueStr.Trim()) == 1)
                        {
                            await _modbusService.WritSingleCoilAsync((byte)SlaveId, (ushort)StartAddress, true);
                            StatusMessage = "✅ 写入成功";
                        }
                        else
                        {
                            StatusMessage = "❌ 写入数值格式错误";
                        }
                        break;
                    case 0x06:
                        // 解析要写入的值 (这里假设写单个，只取 ValueStr 的第一个数字)
                        if (ushort.TryParse(ValueStr, out ushort writVal))
                        {
                            resultStr = await _modbusService.WriteSingleRegisterAsync(
                                (byte)SlaveId, (ushort)StartAddress, writVal);
                            // 显示结果 (把数组转成字符串，逗号隔开)
                            ResultStr = string.Join(",", resultStr);
                            StatusMessage = "✅ 写入成功";

                        }
                        else
                        {
                            StatusMessage = "❌ 写入数值格式错误";
                        }
                        break;
                    case 0x0F:
                        // --- 1. 解析输入值为 bool 数组 ---
                        string[] valuesBool = ValueStr.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
                        bool[] valuesBoolToWrite = new bool[valuesBool.Length];

                        for (var i = 0; i < valuesBool.Length; i++)
                        {
                            string val = valuesBool[i].Trim();

                            // 支持输入 "1" 或 "True"
                            if (val == "1" || val.Equals("True", StringComparison.OrdinalIgnoreCase))
                            {
                                valuesBoolToWrite[i] = true;
                            }
                            else if (val == "0" || val.Equals("False", StringComparison.OrdinalIgnoreCase))
                            {
                                valuesBoolToWrite[i] = false;
                            }
                            else
                            {
                                throw new Exception($"值的格式错误: '{val}' (请输入 1/0 或 True/False)");
                            }
                        }

                        // --- 2. 调用 Service ---
                        await _modbusService.WriteMultipleCoilAsync(
                            (byte)SlaveId,
                            (ushort)StartAddress,
                            valuesBoolToWrite);

                        StatusMessage = "✅ 写入多个线圈成功";
                        break;
                    case 0x10:
                        // --- 1. 解析要写入的 ushort 数组 ---
                        string[] valuesStr = ValueStr.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
                        ushort[] valuesToWrite = new ushort[valuesStr.Length];

                        for (var i = 0; i < valuesStr.Length; i++)
                        {
                            if (ushort.TryParse(valuesStr[i].Trim(), out ushort val))
                            {
                                valuesToWrite[i] = val;
                            }
                            else
                            {
                                throw new Exception($"值的格式错误: '{valuesStr[i]}'");
                            }
                        }
                        resultStr = await _modbusService.WriteMultipleRegisterAsync(
                            (byte)SlaveId,
                            (ushort)StartAddress,
                            valuesToWrite); // 直接把 ushort 数组扔过去
                        // 显示结果 (把数组转成字符串，逗号隔开)
                        ResultStr = string.Join(",", ($"成功写入{resultStr}个寄存器值"));
                        StatusMessage = "✅ 写入成功";
                        break;
                    default:
                        StatusMessage = "错误的功能码";
                        break;
                }
            }
            catch (Exception ex)
            {
                StatusMessage = $"❌ 执行失败: {ex.Message}";
            }
        });

        #region 自动轮寻

        public ICommand StartAutoReadCommand => new RelayCommand(() =>
        {
            if (!IsConnected)
            {
                StatusMessage = "请先连接串口！"; 
                return;
            }
            if (IsAutoReading)
            {
                // === 停止逻辑 ===
                _cts?.Cancel(); // 发送取消信号
                IsAutoReading = false;
                StatusMessage = "已停止监控";
            }
            else
            {
                // === 开始逻辑 ===
                IsAutoReading = true;
                _cts = new CancellationTokenSource();

                // 开启一个后台任务，不要卡死 UI 主线程
                Task.Run(async () =>
                {
                    try
                    {
                        while (!_cts.Token.IsCancellationRequested)
                        {
                            // 1. 读取数据 (调用你的 ModbusService)
                            // 假设我们读地址 0，读 1 个寄存器
                            ushort[] result =
                                await _modbusService.ReadHoldingRegistersAsync((byte)SlaveId, (ushort)StartAddress, 1);

                            // 2. 更新 UI (注意：这是在后台线程，更新 ObservableCollection 通常需要切回 UI 线程，
                            // 但简单的属性绑定 BindableBase 通常没问题，如果报错我们需要用 Application.Current.Dispatcher)
                            if (result != null && result.Length > 0)
                            {
                                //更新界面显示的数值字符串
                                ValueStr = result[0].ToString();

                                //TODO:把数据喂给图表
                            }

                            // 3. 休息一会儿 (采样周期 500ms)
                            await Task.Delay(500, _cts.Token);
                        }
                    }
                    catch (TaskCanceledException)
                    {
                        // 任务被取消，正常退出
                    }
                    catch (Exception ex)
                    {
                        // 出错了，停止轮询
                        IsAutoReading = false;

                        // 注意：这里更新 UI 必须切回主线程，否则会报错
                        System.Windows.Application.Current.Dispatcher.Invoke(() =>
                        {
                            StatusMessage = $"监控异常停止: {ex.Message}";
                        });
                    }
                }, _cts.Token);
            }
        });

        #endregion

        #region 图表界面

        public ICommand OpenChartCommand => new RelayCommand(() =>
        {
            // 1. 创建新窗口的ViewModel，把当前的Modbus服务传递给新窗口，
            // 新窗口可以直接使用现有的串口连接，不需要重连。
            var chartVm = new ChartViewModel(_modbusService);

            // 2. 创建新窗口
            var chartWindow = new LiveChartsWindow();

            // 3. 绑定数据上下文
            chartWindow.DataContext = chartVm;

            // 4. 显示窗口
            chartWindow.Show();
        });

        #endregion

        // --- 私有辅助方法：初始化数据 ---
        private void InitComboDatas()
        {
            // 1. 获取电脑上所有的串口 (如 COM1, COM2)
            PortNameList = SimpleSerialPortImp.GetPortArray();
            // 默认选中第一个，如果有的话
            if (PortNameList.Length > 0) SelectedPortName = PortNameList[0];

            // 2. 波特率 (常用值)
            BaudRateList = new int[] { 4800, 9600, 19200, 38400, 57600, 115200 };
            SelectedBaudRate = 9600; // 默认

            // 3. 校验位 (从枚举里拿)
            ParityList = (Parity[])Enum.GetValues(typeof(Parity));
            SelectedParity = Parity.None; // 默认无校验

            // 4. 数据位
            DataBitsList = new int[] { 7, 8 };
            SelectedDataBits = 8; // 默认8位

            // 5. 停止位
            StopBitsList = (StopBits[])Enum.GetValues(typeof(StopBits));
            SelectedStopBits = StopBits.One; // 默认1位
            // 6. 初始化功能码列表
            FunctionCodeList =
            [
                new FunctionCodeItem { Name = "01 读取线圈", Code = 0x01 },
                new FunctionCodeItem { Name = "02 读取离散输入", Code = 0x02 },
                new FunctionCodeItem { Name = "03 读取保持寄存器", Code = 0x03 },
                new FunctionCodeItem { Name = "04 读取输入寄存器", Code = 0x04 },
                new FunctionCodeItem { Name = "05 写入单个线圈", Code = 0x05 },
                new FunctionCodeItem { Name = "06 写入单个寄存器", Code = 0x06 },
                new FunctionCodeItem { Name = "0F 写入单个线圈", Code = 0x0F },
                new FunctionCodeItem { Name = "10 写入多个寄存器", Code = 0x10 }
            ];
            SelectedFunctionCode = FunctionCodeList[0]; // 默认选中第一个

        }

        // 新增：事件处理方法，用于显示报文
        private void OnRequestSent(byte[] data)
        {
            RequestFrameText = BitConverter.ToString(data).Replace("-", " ");
        }

        private void OnResponseReceived(byte[] data)
        {
            ResponseFrameText = BitConverter.ToString(data).Replace("-", " ");
        }
    }
}