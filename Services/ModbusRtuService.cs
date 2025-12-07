using System;
using System.Collections.Generic;
using System.IO.Ports; // Parity, StopBits
using System.Linq; // 为了方便合并数组
using System.Net;
using System.Threading.Tasks;
using WPF8ModbusRTUDemo.Communication.Implementations;
using WPF8ModbusRTUDemo.Utils;

namespace WPF8ModbusRTUDemo.Services
{
    public class ModbusRtuService
    {
        private SimpleSerialPortImp _serialClient = new SimpleSerialPortImp();

        // --- 新增：定义两个事件，告诉 ViewModel 发生了什么 ---
        public event Action<byte[]>? RequestSent;      // 发送了什么
        public event Action<byte[]>? ResponseReceived; // 收到了什么

        public bool IsOpen => _serialClient.IsOpen;

        public void OpenSerial(string portName, int baudRate, int dataBits, Parity parity, StopBits stopBits)
        {
            _serialClient.Open(portName, baudRate, dataBits, parity, stopBits);
        }

        public void CloseSerial()
        {
            _serialClient.Close();
        }

        // --- 辅助方法：统一发送处理，顺便触发事件 ---
        private async Task<byte[]> SendCommandAsync(List<byte> pdu)
        {
            // 1.计算CRC
            byte[] crc = Crc16.CalculateCrc(pdu.ToArray());
            pdu.AddRange(crc);
            byte[] command = pdu.ToArray();

            // 2.触发事件：告诉外界(ViewModel)我要发报文了
            RequestSent?.Invoke(command);

            // 3.发送并等待接收
            byte[] response = await _serialClient.SendAndReceiveAsync(command);

            // 4.触发事件：告诉外界收到了什么
            ResponseReceived?.Invoke(response);

            return response;
        }

        /// <summary>
        /// 读取保持寄存器 (功能码 03)
        /// </summary>
        public async Task<ushort[]> ReadHoldingRegistersAsync(byte stationId, ushort startAddress, ushort quantity)
        {
            //构造PDU（不含CRC）
            List<byte> pdu = new List<byte>()
            {
                stationId, 0x03,
                (byte)(startAddress >> 8), (byte)(startAddress & 0xFF),
                (byte)(quantity >> 8), (byte)(quantity & 0xFF)
            };

            //发送
            byte[] response = await SendCommandAsync(pdu);

            //校验

            if (response.Length < 5) throw new Exception("响应太短");
            if (!Crc16.CheckCrc(response)) throw new Exception("CRC 校验失败");
            if (response[1] >= 0x80) throw new Exception($"设备异常: {response[2]:X2}");

            //解析
            int byteCount = response[2];
            ushort[] result = new ushort[byteCount / 2];
            for (var i = 0; i < result.Length; i++)
            {
                result[i] = (ushort)((response[3 + i * 2] << 8) | response[4 + i * 2]);
            }

            return result;

            //// --- 1. 构造不带CRC的指令 ---
            //// 格式：[站号][功能码][地址高][地址低][数量高][数量低]
            //List<byte> pdu = new List<byte>();
            //pdu.Add(stationId);
            //pdu.Add(0x03);
            //pdu.Add((byte)(startAddress >> 8));
            //pdu.Add((byte)(startAddress & 0xFF));
            //pdu.Add((byte)(quantity >> 8));
            //pdu.Add((byte)(quantity & 0xFF));

            //// --- 2. 计算CRC并追加 ---
            //byte[] crc = Crc16.CalculateCrc(pdu.ToArray());
            //pdu.AddRange(crc);

            //byte[] command = pdu.ToArray(); // 最终发送的报文

            //// --- 3. 发送并接收 ---
            //byte[] response = await _serialClient.SendAndReceiveAsync(command);

            //// --- 4. 校验响应 ---
            //// A. 长度校验 (至少包含：站号+功能码+字节数+数据...+CRC2字节)
            //if (response.Length < 5) throw new Exception("响应太短");

            //// B. CRC 校验
            //if (!Crc16.CheckCrc(response)) throw new Exception("CRC 校验失败");

            //// C. 错误码校验
            //if (response[1] >= 0x80) throw new Exception($"设备异常: {response[2]:X2}");

            //// --- 5. 解析数据 ---
            //int byteCount = response[2];
            //ushort[] result = new ushort[byteCount / 2];

            //for (int i = 0; i < result.Length; i++)
            //{
            //    // 数据从第3个字节开始 (下标3)
            //    // [站号][功能码][字节数][数据高][数据低]...[CRC][CRC]
            //    result[i] = (ushort)((response[3 + i * 2] << 8) | response[4 + i * 2]);
            //}

            //return result;
        }

        /// <summary>
        /// 读取线圈 (功能码 01)
        /// </summary>
        public async Task<bool[]> ReadCoilAsync(byte stationId, ushort startAddress, ushort quantity)
        {
            //构造PDU
            List<byte> pdu = [
            stationId, 0x01,
            (byte)(startAddress >> 8), (byte)(startAddress & 0xFF),
            (byte)(quantity >> 8), (byte)(quantity & 0xFF)
            ];

            //发送
            byte[] response = await SendCommandAsync(pdu);

            //校验
            if (response.Length < 5) throw new Exception("响应太短");
            if (!Crc16.CheckCrc(response)) throw new Exception("CRC 校验失败");
            if (response[1] >= 0x80) throw new Exception($"设备异常：{response[2]:X2}");

            //解析
            int byteCount = response[2];
            bool[] result = new bool[quantity]; // 数组大小 = 请求的 "数量"
            int resultIndex = 0;

            for (int i = 0; i < byteCount; i++) // 遍历每一个数据字节
            {
                byte currentByte = response[3 + i]; // 数据从第3个字节开始
                for (int j = 0; j < 8; j++) // 遍历这个字节里的 8 个位
                {
                    if (resultIndex >= quantity) break; // 如果已解析够数量，就停止

                    // (currentByte & (1 << j)) 检查第 j 位是不是 1
                    result[resultIndex] = (currentByte & (1 << j)) != 0;
                    resultIndex++;
                }
            }
            return result;
        }

        /// <summary>
        /// 读取离散输入 (功能码 02)
        /// </summary>
        public async Task<bool[]> ReadDiscreteInputAsync(byte stationId, ushort startAddress, ushort quantity)
        {
            // 构造PDU
            List<byte> pdu =
            [
                stationId, 0x02,
                (byte)(startAddress >> 8), (byte)(startAddress & 0xFF),
                (byte)(quantity >> 8), (byte)(quantity & 0xFF)
            ];

            //发送
            byte[] response = await SendCommandAsync(pdu);

            // 校验
            if(response.Length < 5) throw new Exception("响应太短");
            if(!Crc16.CheckCrc(response)) throw new Exception("CRC 校验失败");
            if (response[1] >= 0x80) throw new Exception($"设备异常：{response[2]:X2}");

            //解析
            int byteCount = response[2];
            bool[] result = new bool[quantity];
            int resultIndex = 0;

            for (int i = 0; i < byteCount; i++)
            {
                byte currentByte = response[3 + i];
                for (int j = 0; j < 8; j++)
                {
                    if (resultIndex >= quantity) break;
                    result[resultIndex] = (currentByte & (1 << j)) != 0;
                    resultIndex++;
                }
            }
            return result;
        }

        /// <summary>
        /// 读取输入寄存器 (功能码 04)
        /// </summary>
        public async Task<ushort[]> ReadInputRegisterAsync(byte stationId, ushort startAddress, ushort quantity)
        {
            // 构造PDU
            List<byte> pdu =
            [
                stationId, 0x04,
                (byte)(startAddress >> 8), (byte)(startAddress & 0xFF),
                (byte)(quantity >> 8), (byte)(quantity & 0xFF)
            ];

            //发送
            byte[] response = await SendCommandAsync(pdu);

            // 校验
            if (response.Length < 5) throw new Exception("响应太短");
            if (!Crc16.CheckCrc(response)) throw new Exception("CRC 校验失败");
            if (response[1] >= 0x80) throw new Exception($"设备异常：{response[2]:X2}");

            //解析
            int byteCount = response[2];
            ushort[] result = new ushort[byteCount / 2];
            for (var i = 0; i < result.Length; i++)
            {
                result[i] = (ushort)((response[3 + i * 2] << 8) | response[4 + i * 2]);
            }

            return result;
        }

        /// <summary>
        /// 05 写入单个线圈
        /// </summary>
        public async Task WritSingleCoilAsync(byte stationId, ushort address, bool value)
        {
            // 构造 PDU
            List<byte> pdu =
            [
                stationId, 0x05,
                (byte)(address >> 8), (byte)(address & 0xFF),
                (byte)(value ? 0xFF : 0x00), (byte)(0x00)
            ];

            //发送
            byte[] response = await SendCommandAsync(pdu);

            // 校验
            if (response.Length < 5) throw new Exception("响应太短");
            if (!Crc16.CheckCrc(response)) throw new Exception("CRC 校验失败");
            if (response[1] >= 0x80) throw new Exception($"设备异常：{response[2]:X2}");

        }

        /// <summary>
        /// 06 写入单个寄存器
        /// </summary>
        public async Task<ushort> WriteSingleRegisterAsync(byte stationId, ushort address, ushort value)
        {
            // 构造 PDU
            List<byte> pdu = new List<byte>
            {
                stationId, 0x06,
                (byte)(address >> 8), (byte)(address & 0xFF),
                (byte)(value >> 8), (byte)(value & 0xFF)
            };

            // 发送
            byte[] response = await SendCommandAsync(pdu);

            // 校验
            if (response.Length < 8) throw new Exception("响应太短"); // 写响应固定8字节
            if (!Crc16.CheckCrc(response)) throw new Exception("CRC 校验失败");
            if (response[1] >= 0x80) throw new Exception($"设备异常: {response[2]:X2}");

            // 06功能的正常响应应该是回传发送的报文，可以再严格校验一下，这里暂且认为没报错就是成功
            //解析
            int byteCount = response[2];
            ushort result = (ushort)((response[4] << 8) | response[5]);

            return result;
        }

        /// <summary>
        /// 0F 写入多个线圈
        /// </summary>
        /// <param name="stationId">站号</param>
        /// <param name="startAddress">起始地址</param>
        /// <param name="values">要写入的 bool 数组 (True/False)</param>
        public async Task WriteMultipleCoilAsync(byte stationId, ushort startAddress, bool[] values)
        {
            if (values == null || values.Length == 0)
            {
                throw new Exception("值不能为空");
            }

            ushort quantity = (ushort)values.Length; // 线圈数量

            // --- 1. 计算需要的字节数 ---
            // 例如：写 2 个线圈 -> 1 字节
            //       写 9 个线圈 -> 2 字节
            // 公式：(数量 + 7) / 8
            byte byteCount = (byte)((quantity + 7) / 8);

            // --- 2. 进行“位压缩” (Bit Packing) ---
            byte[] dataBytes = new byte[byteCount];
            for (int i = 0; i < quantity; i++)
            {
                if (values[i]) // 如果是 True (On)
                {
                    int byteIndex = i / 8; // 第几个字节
                    int bitIndex = i % 8;  // 字节里的第几个位

                    // 使用“或运算”把对应的位设为 1
                    dataBytes[byteIndex] |= (byte)(1 << bitIndex);
                }
            }

            // --- 3. 构造 PDU ---
            List<byte> pdu = new List<byte>
            {
                stationId, 0x0F,
                (byte)(startAddress >> 8), (byte)(startAddress & 0xFF),
                (byte)(quantity >> 8), (byte)(quantity & 0xFF),
                byteCount
            };
            pdu.AddRange(dataBytes); // 添加压缩后的数据

            // --- 4. 发送 ---
            byte[] response = await SendCommandAsync(pdu);

            // --- 5. 校验 ---
            if (response.Length == 5 && response[1] >= 0x80)
                throw new Exception($"设备异常: {response[2]:X2}");

            if (response.Length < 8)
                throw new Exception("响应太短");

            if (!Crc16.CheckCrc(response))
                throw new Exception("CRC 校验失败");

            ushort respAddress = (ushort)((response[2] << 8) | response[3]);
            ushort respQuantity = (ushort)((response[4] << 8) | response[5]);

            if (respAddress != startAddress || respQuantity != quantity)
                throw new Exception("响应的地址或数量与请求不符");
        }

        /// <summary>
        /// 10 写入多个寄存器
        /// </summary>
        /// <param name="stationId">站号</param>
        /// <param name="startAddress">起始地址</param>
        /// <param name="values">要写入的 ushort 数组</param>
        public async Task<byte> WriteMultipleRegisterAsync(byte stationId, ushort startAddress, ushort[] values)
        {
            if (values == null || values.Length == 0)
            {
                throw new Exception("值不能为空");
            }

            ushort quantity = (ushort)values.Length;  // 寄存器数量
            byte byteCount = (byte)(quantity * 2);    // 数据字节数

            // 构造 PDU (总长度 = 6字节固定 + N字节数据)
            List<byte> pdu = new List<byte>
            {
                stationId, 0x10,                      // 站号, 功能码
                (byte)(startAddress >> 8), (byte)(startAddress & 0xFF), // 起始地址
                (byte)(quantity >> 8), (byte)(quantity & 0xFF),         // 寄存器数量
                byteCount                                               // 数据字节数
            };

            // 循环添加数据 (把 ushort 拆成 高-低 字节)
            foreach (var v in values)
            {
                pdu.Add((byte)(v >> 8));   // 高位
                pdu.Add((byte)(v & 0xFF)); // 低位
            }

            // 发送 (SendCommanAsync 会自动加 CRC)
            byte[] response = await SendCommandAsync(pdu);

            // 校验 (先检查错误响应，再检查正常响应)
            if (response.Length == 5 && response[1] >= 0x80)
            {
                throw new Exception($"设备异常: {response[2]:X2}");
            }
            if (response.Length < 8) // 正常响应固定8字节
            {
                throw new Exception("响应太短");
            }
            if (!Crc16.CheckCrc(response))
            {
                throw new Exception("CRC 校验失败");
            }

            // 正常响应报文是：[站号][10H][起始地址H][起始地址L][数量H][数量L][CRCH][CRCL]
            // 校验返回的地址和数量是否正确
            ushort respAddress = (ushort)((response[2] << 8) | response[3]);
            ushort respQuantity = (ushort)((response[4] << 8) | response[5]);

            if (respAddress != startAddress || respQuantity != quantity)
            {
                throw new Exception("响应的地址或数量与请求不符");
            }

            
            return (byte)((response[4] << 8) | response[5]);
        }
    }
}