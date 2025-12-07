using System;

namespace WPF8ModbusRTUDemo.Utils // 建议放在 Utils 文件夹
{
    public static class Crc16
    {
        public static byte[] CalculateCrc(byte[] data)
        {
            int len = data.Length;
            if (len > 0)
            {
                ushort crc = 0xFFFF;

                for (int i = 0; i < len; i++)
                {
                    crc = (ushort)(crc ^ (data[i]));
                    for (int j = 0; j < 8; j++)
                    {
                        crc = (crc & 1) != 0 ? (ushort)((crc >> 1) ^ 0xA001) : (ushort)(crc >> 1);
                    }
                }
                byte hi = (byte)((crc & 0xFF00) >> 8); //高位置
                byte lo = (byte)(crc & 0x00FF); //低位置
                // 注意：CRC在报文末尾是“低位在前，高位在后” (Little-Endian)
                return BitConverter.IsLittleEndian ? new byte[] { lo, hi } : new byte[] { hi, lo };
            }
            return new byte[] { 0, 0 };
        }

        /// <summary>
        /// 验证接收到的报文 CRC 是否正确
        /// </summary>
        public static bool CheckCrc(byte[] response)
        {
            if (response.Length < 3) return false;

            // 1. 提取报文末尾的 2 个字节 (收到的CRC)
            byte receivedLow = response[response.Length - 2];
            byte receivedHigh = response[response.Length - 1];

            // 2. 提取前面的数据部分 (需要校验的内容)
            byte[] dataToCheck = new byte[response.Length - 2];
            Array.Copy(response, 0, dataToCheck, 0, dataToCheck.Length);

            // 3. 自己算一遍
            byte[] calculatedCrc = CalculateCrc(dataToCheck);

            // 4. 对比
            return receivedLow == calculatedCrc[0] && receivedHigh == calculatedCrc[1];
        }
    }
}