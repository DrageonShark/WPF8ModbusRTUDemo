using System;
using System.IO.Ports; 
using System.Threading.Tasks;

namespace WPF8ModbusRTUDemo.Communication.Abstractions
{
    public interface ISimpleSerialPortService : IDisposable
    {
        bool IsOpen { get; }

        // 不需要把 GetPortArray 放在接口里，静态方法直接调用类即可，或者作为属性
        // string[] PortNames { get; } 

        /// <summary>
        /// 配置并打开串口 (增加了必要的参数)
        /// </summary>
        void Open(string portName, int baudRate, int dataBits, Parity parity, StopBits stopBits);

        /// <summary>
        /// 关闭串口
        /// </summary>
        void Close();

        /// <summary>
        /// 发送数据 (Modbus RTU 核心方法)
        /// </summary>
        Task WriteDataAsync(byte[] data);

        /// <summary>
        /// 发送并等待接收 (这是最适合 Modbus 的方法)
        /// </summary>
        Task<byte[]> SendAndReceiveAsync(byte[] command);
    }
}