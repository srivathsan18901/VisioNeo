using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace BasicDemo
{
    internal class VisionSettings
    {
        public float Exposure { get; set; }
        public float Gain { get; set; }
        public float FrameRate { get; set; }
        public string PixelFormat { get; set; }

        public bool IsTemplateMatching { get; set; }
        public bool IsMultipleTemplate { get; set; }
        public bool IsOCR { get; set; }
        public bool IsMeasurement { get; set; }
        public bool IsCircleMeasurement { get; set; }
    }
}
