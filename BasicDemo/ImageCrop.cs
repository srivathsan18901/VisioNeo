using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace BasicDemo
{
    internal class ImageCrop
    {
        public Bitmap CropImg(Bitmap b, Rectangle r)
        {
            var nb = new Bitmap(r.Width, r.Height);
            using (Graphics g = Graphics.FromImage(nb))
            {
                g.DrawImage(b, 0, 0, r, GraphicsUnit.Pixel);
                return nb;
            }
        }
    }
}
