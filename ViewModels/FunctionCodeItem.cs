using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace WPF8ModbusRTUDemo.ViewModels
{
    public class FunctionCodeItem
    {
        public string Name { get; set; } // 显示的名字 (如 "03 读取寄存器")
        public int Code { get; set; }    // 实际代码 (如 3)
    }

}
