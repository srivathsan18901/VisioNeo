using System;
using System.Reflection;
using System.Windows.Forms;
using System.Drawing;
using System.Drawing.Drawing2D;


namespace BasicDemo
{
    public partial class FrmStartup : Form
    {
        private Timer timer;
        private int progressValue = 0;

        public FrmStartup()
        {
            InitializeComponent();
            LblMsg.BackColor = Color.Transparent;
            LblSoft.BackColor = Color.Transparent;
            label3.BackColor = Color.Transparent;
            pictureBox1.BackColor = Color.Transparent;
        }

        private void FrmStartup_Load(object sender, EventArgs e)
        {
            PrgBar.ForeColor = System.Drawing.Color.Green;

            string version = Assembly.GetExecutingAssembly().GetName().Version.ToString();
            LblSoft.Text = "Version: " + version;

            timer = new Timer();
            timer.Interval = 50;
            timer.Tick += Timer_Tick;
            timer.Start();
        }

        private void Timer_Tick(object sender, EventArgs e)
        {
            progressValue += 2;

            if (progressValue <= 100)
            {
                PrgBar.Value = progressValue;
                LblMsg.Text = $"Loading... {progressValue}%";
            }
            else
            {

                timer.Stop();
                this.Close();

            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (LinearGradientBrush brush = new LinearGradientBrush(
                this.ClientRectangle,
                Color.LightYellow,       
                Color.LightSkyBlue,      
                LinearGradientMode.Vertical))
            {
                e.Graphics.FillRectangle(brush, this.ClientRectangle);
            }
        
        }
    }
}
