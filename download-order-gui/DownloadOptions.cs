using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace download_order_gui
{
    public class DownloadOptions
    {
        public string OptionName { get; set; } = "";
        public string OptionDownloadLink { get; set; } = "";
        public bool IsOptionInstalled { get; set; } = false;
    }
}
