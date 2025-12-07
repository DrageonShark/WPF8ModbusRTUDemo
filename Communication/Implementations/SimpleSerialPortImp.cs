using System;
using System.IO.Ports;
using System.Threading.Tasks;
using WPF8ModbusRTUDemo.Communication.Abstractions;

namespace WPF8ModbusRTUDemo.Communication.Implementations
{
    public class SimpleSerialPortImp : ISimpleSerialPortService
    {
        private SerialPort _serialPort;

        public bool IsOpen => _serialPort != null && _serialPort.IsOpen;

        // 静态方法可以保留在这里，供 ViewModel 初始化下拉框使用
        public static string[] GetPortArray()
        {
            return SerialPort.GetPortNames();
        }

        /// <summary>
        /// 打开串口
        /// </summary>
        public void Open(string portName, int baudRate, int dataBits, Parity parity, StopBits stopBits)
        {
            Dispose(); // 先关再开，防止冲突

            _serialPort = new SerialPort();
            _serialPort.PortName = portName;
            _serialPort.BaudRate = baudRate;
            _serialPort.DataBits = dataBits;
            _serialPort.Parity = parity;
            _serialPort.StopBits = stopBits;

            // 设置读写超时，防止程序卡死 (Modbus很重要)
            _serialPort.ReadTimeout = 1000;
            _serialPort.WriteTimeout = 1000;

            _serialPort.Open();
        }

        public void Close()
        {
            Dispose();
        }

        public void Dispose()
        {
            if (_serialPort != null)
            {
                if (_serialPort.IsOpen) _serialPort.Close();
                _serialPort.Dispose();
                _serialPort = null;
            }
        }

        /// <summary>
        /// 单纯发送数据
        /// </summary>
        public async Task WriteDataAsync(byte[] data)
        {
            if (!IsOpen) throw new Exception("串口未打开");
            // 串口写入通常很快，用 Task.Run 包装一下或者是直接 Write 都可以
            _serialPort.Write(data, 0, data.Length);
            await Task.CompletedTask;
        }

        /// <summary>
        /// 发送并接收 (Modbus RTU 推荐用法)
        /// </summary>
        public async Task<byte[]> SendAndReceiveAsync(byte[] command)
        {
            if (!IsOpen) throw new Exception("串口未打开");

            // 1. 清空缓存，防止读到旧数据
            _serialPort.DiscardInBuffer();
            _serialPort.DiscardOutBuffer();

            // 2. 发送
            _serialPort.Write(command, 0, command.Length);

            // 3. 简单的延时等待 (模拟同步通信)
            // Modbus RTU 甚至可以通过计算波特率来精确延时，这里先简单处理
            await Task.Delay(100);

            // 4. 读取
            int bytesToRead = _serialPort.BytesToRead;
            if (bytesToRead == 0) return new byte[0];

            byte[] buffer = new byte[bytesToRead];
            _serialPort.Read(buffer, 0, bytesToRead);

            return buffer;
        }
    }
}