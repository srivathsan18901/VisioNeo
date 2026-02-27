
using MvCameraControl;
using Newtonsoft.Json;
using OpenCvSharp;
using OpenCvSharp.Extensions;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Net;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Tesseract;
using Timer = System.Windows.Forms.Timer;



namespace BasicDemo
{

    #region DECLARATION

    public partial class MainForm : Form
    {
        readonly DeviceTLayerType enumTLayerType = DeviceTLayerType.MvGigEDevice | DeviceTLayerType.MvUsbDevice
            | DeviceTLayerType.MvGenTLGigEDevice | DeviceTLayerType.MvGenTLCXPDevice | DeviceTLayerType.MvGenTLCameraLinkDevice | DeviceTLayerType.MvGenTLXoFDevice;

        List<IDeviceInfo> deviceInfoList = new List<IDeviceInfo>();
        IDevice device = null;

        private Mat sourceImage, resultImage;
        Rectangle _rec, abs_rec;
        OpenCvSharp.Point Hminloc, Hmaxloc, Sminloc, Smaxloc;
        private List<double> H_maxValcntList = new List<double>();
        private List<double> S_maxValcntList = new List<double>();

        bool isGrabbing = false;
        bool isRecord = false;
        Thread receiveThread = null;

        private IFrameOut frameForSave;
        private readonly object saveImageLock = new object();
        private bool isTemplateMatchingEnabled = false;
        Bitmap Captured_image, Original_image, TempImg;

        private string updatedIp = string.Empty;
        private string updatedSubnet = string.Empty;
        private string updatedGateway = string.Empty;
        Bitmap LocateTemp;
        private System.Drawing.Point startPoint, endPoint;
        private bool isDrawing = false;
        private bool isMeasurementMode = false;
        private double pixelToMM = 0.063;
        private Rectangle rectStartEnd;
        private bool isLineMeasurement = false;
        private bool isRectangleMeasurement = false;

        private bool templocatecheck = false;
        private Rectangle objectRect = Rectangle.Empty;
        private bool isROIMatchingActive = false;
        OpenCvSharp.Point Holesminloc, Holesmaxloc;
        private List<double> Holes_cntList = new List<double>();
        private bool isOCRRequested = false;
        private bool isOCVRequested = false;
        private string expectedOCVText = "";
        private bool isCoordinateDetectionEnabled = false;

        private string selectedFolderPath = string.Empty;
        private bool isCircleMeasurementEnabled = false;

        private int logRowCounter = 1; // To keep track of S.No
        private Timer resultTimer;
        private Timer autoTriggerTimer;
        private TesseractEngine ocrEngine;
        private bool aiOcrEnabled = false;
        private bool trainModeEnabled = false;
        private bool extendModeEnabled = false;

        // ROI
        private List<Rectangle> trainedRois = new List<Rectangle>();
        private List<string> trainedTexts = new List<string>();
        // private Point startPoint;
        // ===== TRAIN DRAWING =====
        private bool isTrainDrawing = false;
        private Rectangle trainRect = Rectangle.Empty;

        // ===== CHECK DRAWING =====
        private bool isCheckDrawing = false;
        private Rectangle checkRect = Rectangle.Empty;

        // Trained Text
        private string trainedText = "";
        private string previewText = "";
        bool ocrPass = false;
        bool ocrInspectionDone = false;
        bool isTrainingOCR = false;

        private int ocrHitCount = 0;
        private const int OCR_REQUIRED_HITS = 3;   // Keyence-style




        #endregion

        public MainForm()
        {
            InitializeComponent();

            SDKSystem.Initialize();

            Control.CheckForIllegalCrossThreadCalls = false;

            //label7.BackColor = Color.Transparent;
            //pictureBox3.BackColor = Color.Transparent;

            APP_CLOSE.BackColor = Color.Transparent;
            //pictureBox3.BackColor = Color.Transparent;
            label6.BackColor = Color.Transparent;
            groupBox1.BackColor = Color.Transparent;
            groupBox2.BackColor = Color.Transparent;
            cbSoftTrigger.BackColor = Color.Transparent;
            label5.BackColor = Color.Transparent;

            ipSet_panel.Visible = false;
            OK_Image.Visible = false;
            NG_Image.Visible = false;
            Offline_btn.Enabled = true;
            Btn_Capture.Enabled = true;
            Multiple_Image.Visible = false;
            Single_Image.Visible = false;
            Line_measure.Visible = false;
            Rectangle_measure.Visible = false;
            btn_process.Visible = false;
            Circle_measurement.Visible = false;

            Single_Image.CheckedChanged += Single_Image_CheckedChanged;
            Multiple_Image.CheckedChanged += Multiple_Image_CheckedChanged;

            Line_measure.CheckedChanged += Line_measure_CheckedChanged;
            Rectangle_measure.CheckedChanged += Rectangle_measure_CheckedChanged;
            isOCRRequested = false;
            Auto_Trigger.Enabled = true;
            btnSaveSettings.Enabled = true;
            btnLoadSettings.Enabled = true;
            TrainMode_btn.Visible = false;
            Extand_btn.Visible = false;
            InitOCR();
            aiOcrEnabled = false;

            AI_OCR.Text = "AI_OCR";
            AI_OCR.BackColor = SystemColors.Control;
            clear_btn.Visible = false;
            checkROI_btn.Visible = false;

        }
        private void InitOCR()
        {
            ocrEngine = new TesseractEngine(@"./testdata", "eng", EngineMode.Default);

            ocrEngine.SetVariable("tessedit_char_whitelist",
                "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789");

            // ✅ BEST for printed labels
            ocrEngine.DefaultPageSegMode = PageSegMode.SingleLine;
        }

        private string Normalize(string s)
        {
            if (string.IsNullOrWhiteSpace(s))
                return "";

            // Keep ONLY A–Z and 0–9
            s = Regex.Replace(s.ToUpper(), @"[^A-Z0-9]", "");

            return s;
        }

        private Rectangle TranslateToPictureBoxRect(PictureBox pb, Rectangle imageRect)
        {
            if (pb.Image == null)
                return Rectangle.Empty;

            float imgW = pb.Image.Width;
            float imgH = pb.Image.Height;

            float pbW = pb.ClientSize.Width;
            float pbH = pb.ClientSize.Height;

            float scale = Math.Min(pbW / imgW, pbH / imgH);

            float displayW = imgW * scale;
            float displayH = imgH * scale;


            float offsetX = (pbW - displayW) / 2f;
            float offsetY = (pbH - displayH) / 2f;

            int x = (int)(imageRect.X * scale + offsetX);
            int y = (int)(imageRect.Y * scale + offsetY);
            int w = (int)(imageRect.Width * scale);
            int h = (int)(imageRect.Height * scale);

            return new Rectangle(x, y, w, h);
        }

        private void Extand_btn_Click(object sender, EventArgs e)
        {

            if (trainedRois.Count == 0)
            {
                MessageBox.Show("Train first!");
                return;
            }
            ProcessCapture();

            extendModeEnabled = true;
            if (extendModeEnabled)
            {
                Extand_btn.BackColor = Color.LightGreen;
                Extand_btn.ForeColor = Color.White;
            }
            else
            {
                Extand_btn.BackColor = SystemColors.Control;
                Extand_btn.ForeColor = Color.Black;
            }
            Result_Image.Cursor = Cursors.Cross;
        }

        private void Txt_ExctOCR_TextChanged(object sender, EventArgs e)
        {
            // Show the button only when text is entered
            btn_process.Visible = !string.IsNullOrWhiteSpace(Txt_ExctOCR.Text);
        }

        private void ShowErrorMsg(string message, int errorCode)
        {
            string errorMsg;
            if (errorCode == 0)
            {
                errorMsg = message;
            }
            else
            {
                errorMsg = message + ": Error =" + String.Format("{0:X}", errorCode);
            }

            switch (errorCode)
            {
                case MvError.MV_E_HANDLE: errorMsg += " Error or invalid handle "; break;
                case MvError.MV_E_SUPPORT: errorMsg += " Not supported function "; break;
                case MvError.MV_E_BUFOVER: errorMsg += " Cache is full "; break;
                case MvError.MV_E_CALLORDER: errorMsg += " Function calling order error "; break;
                case MvError.MV_E_PARAMETER: errorMsg += " Incorrect parameter "; break;
                case MvError.MV_E_RESOURCE: errorMsg += " Applying resource failed "; break;
                case MvError.MV_E_NODATA: errorMsg += " No data "; break;
                case MvError.MV_E_PRECONDITION: errorMsg += " Precondition error, or running environment changed "; break;
                case MvError.MV_E_VERSION: errorMsg += " Version mismatches "; break;
                case MvError.MV_E_NOENOUGH_BUF: errorMsg += " Insufficient memory "; break;
                case MvError.MV_E_UNKNOW: errorMsg += " Unknown error "; break;
                case MvError.MV_E_GC_GENERIC: errorMsg += " General error "; break;
                case MvError.MV_E_GC_ACCESS: errorMsg += " Node accessing condition error "; break;
                case MvError.MV_E_ACCESS_DENIED: errorMsg += " No permission "; break;
                case MvError.MV_E_BUSY: errorMsg += " Device is busy, or network disconnected "; break;
                case MvError.MV_E_NETER: errorMsg += " Network error "; break;
            }

            MessageBox.Show(errorMsg, "PROMPT");
        }

        private void bnEnum_Click(object sender, EventArgs e)
        {
            RefreshDeviceList();
        }

        private void RefreshDeviceList()
        {
            cbDeviceList.Items.Clear();
            int nRet = DeviceEnumerator.EnumDevices(enumTLayerType, out deviceInfoList);
            if (nRet != MvError.MV_OK)
            {

                ShowErrorMsg("Enumerate devices fail!", nRet);
                return;

            }

            for (int i = 0; i < deviceInfoList.Count; i++)
            {

                IDeviceInfo deviceInfo = deviceInfoList[i];
                if (deviceInfo.UserDefinedName != "")
                {
                    cbDeviceList.Items.Add(deviceInfo.TLayerType.ToString() + ": " + deviceInfo.UserDefinedName + " (" + deviceInfo.SerialNumber + ")");
                }
                else
                {
                    cbDeviceList.Items.Add(deviceInfo.TLayerType.ToString() + ": " + deviceInfo.ManufacturerName + " " + deviceInfo.ModelName + " (" + deviceInfo.SerialNumber + ")");
                }

            }

            if (deviceInfoList.Count != 0)
            {
                cbDeviceList.SelectedIndex = 0;
                UpdateTextBox(cbDeviceList.SelectedItem.ToString());
                UpdateDeviceDetails(deviceInfoList[0]);
                bnOpen.Enabled = true;
            }
            else
            {

                bnOpen.Enabled = false;
                bnClose.Enabled = false;
                UpdateTextBox("No device connected");
                UpdateSysMessage("Device not found", System.Drawing.Color.Red);
                //string gifPath = @"Temp\Reference\Escaping ball.gif"; 
                //pictureBox1.Image = Image.FromFile(gifPath);
                //pictureBox1.SizeMode = PictureBoxSizeMode.Zoom;

            }

        }

        #region measurement

        private void PerformCircleMeasurement(Bitmap bitmap)
        {
            if (bitmap == null) return;

            try
            {
                // Convert Bitmap to OpenCvSharp Mat
                Mat mat = BitmapConverter.ToMat(bitmap);

                //// Convert to grayscalec
                //Mat gray = new Mat();
                //Cv2.CvtColor(mat, gray, ColorConversionCodes.BGR2GRAY);

                if (mat.Channels() == 1)
                {
                    Cv2.CvtColor(mat, mat, ColorConversionCodes.GRAY2BGR);
                }

                // Convert to grayscale
                Mat gray = new Mat();
                Cv2.CvtColor(mat, gray, ColorConversionCodes.BGR2GRAY);

                // Apply Gaussian Blur to smooth the image and reduce noise
                Cv2.GaussianBlur(gray, gray, new OpenCvSharp.Size(9, 9), 2, 2);

                // Hough Circle Detection
                CircleSegment[] circles = Cv2.HoughCircles(
                    gray,
                    HoughModes.Gradient,
                    dp: 1,
                    minDist: 20,
                    param1: 130,
                    param2: 45,
                    minRadius: 10,
                    maxRadius: 100

                );

                // Draw detected circles
                foreach (var circle in circles)
                {
                    OpenCvSharp.Point center = new OpenCvSharp.Point((int)circle.Center.X, (int)circle.Center.Y);

                    // Draw the outer circle
                    Cv2.Circle(mat, center, (int)circle.Radius, Scalar.Green, 3);

                    // Draw the center of the circle
                    Cv2.Circle(mat, center, 3, Scalar.Blue, -1);

                    // Update status
                    UpdateSysMessage($"Circle Detected → Center: ({center.X}, {center.Y}), Radius: {circle.Radius:F2}", Color.Green);

                }
                // Display result in PictureBox
                Result_Image.Image?.Dispose();
                Result_Image.Image = BitmapConverter.ToBitmap(mat);
            }

            catch (Exception ex)
            {

                MessageBox.Show($"Circle detection error: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);

            }

        }
        private void Measurement_btn_Click(object sender, EventArgs e)
        {

            if (isMeasurementMode)
            {

                isMeasurementMode = false;
                Line_measure.Visible = false;
                Rectangle_measure.Visible = false;
                Circle_measurement.Visible = false;
                Measurement_btn.Text = "Start Measurement";
                UpdateSysMessage("Measurement mode disabled.", Color.Red);
                Measurement_btn.BackColor = Color.Green;

            }
            else
            {
                isMeasurementMode = true;
                Line_measure.Visible = true;
                Rectangle_measure.Visible = true;
                Circle_measurement.Visible = true;
                Measurement_btn.Text = "Stop Measurement";
                UpdateSysMessage("Measurement mode enabled. Draw a line or rectangle to measure.", Color.DarkOrange);
                Measurement_btn.BackColor = Color.Red;

            }

        }

        private void Measurement_btn_MouseEnter(object sender, EventArgs e)
        {

            if (Measurement_btn.Text == "Start Measurement")
            {

                Measurement_btn.BackColor = Color.LightGreen;

            }
            else if (Measurement_btn.Text == "Stop Measurement")
            {

                Measurement_btn.BackColor = Color.LightCoral;

            }

        }

        private void Measurement_btn_MouseLeave(object sender, EventArgs e)
        {

            if (Measurement_btn.Text == "Start Measurement")
            {

                Measurement_btn.BackColor = Color.Green;

            }
            else if (Measurement_btn.Text == "Stop Measurement")
            {

                Measurement_btn.BackColor = Color.Red;
            }

        }

        private void Circle_measurement_CheckedChanged(object sender, EventArgs e)
        {

            isCircleMeasurementEnabled = Circle_measurement.Checked;

        }
        #region picture box 1
        private void pictureBox1_MouseDown(object sender, MouseEventArgs e)
        {
            if (!isMeasurementMode || pictureBox1.Image == null)
                return;

            isDrawing = true;        // measurement only
            startPoint = e.Location;
        }

        private void pictureBox1_Paint(object sender, PaintEventArgs e)
        {

            if (startPoint == System.Drawing.Point.Empty || endPoint == System.Drawing.Point.Empty) return;

            using (Pen pen = new Pen(Color.Red, 2))
            {
                if (isLineMeasurement)
                {
                    e.Graphics.DrawLine(pen, startPoint, endPoint);

                    double pixelDistance = Math.Sqrt(Math.Pow(endPoint.X - startPoint.X, 2) + Math.Pow(endPoint.Y - startPoint.Y, 2));
                    double realDistance = pixelDistance * pixelToMM;
                    string lengthText = $"{realDistance:F2} mm";
                    using (Font font = new Font("Arial", 12))
                    {
                        e.Graphics.DrawString(lengthText, font, Brushes.Yellow, endPoint.X + 5, endPoint.Y + 5);
                    }
                }
                else if (isRectangleMeasurement)
                {

                    int width = Math.Abs(endPoint.X - startPoint.X);
                    int height = Math.Abs(endPoint.Y - startPoint.Y);
                    e.Graphics.DrawRectangle(pen, Math.Min(startPoint.X, endPoint.X), Math.Min(startPoint.Y, endPoint.Y), width, height);
                    double realWidth = width * pixelToMM;
                    double realHeight = height * pixelToMM;
                    string widthText = $"Width: {realWidth:F2} mm";
                    string heightText = $"Height: {realHeight:F2} mm";
                    using (Font font = new Font("Arial", 12))
                    {

                        e.Graphics.DrawString(widthText, font, Brushes.Yellow, Math.Min(startPoint.X, endPoint.X), Math.Min(startPoint.Y, endPoint.Y) - 20);
                        e.Graphics.DrawString(heightText, font, Brushes.Yellow, Math.Min(startPoint.X, endPoint.X) + width + 5, Math.Min(startPoint.Y, endPoint.Y) + height / 2);

                    }

                }

            }

        }
        private void pictureBox1_MouseMove(object sender, MouseEventArgs e)
        {

            if (!isDrawing || !isMeasurementMode || pictureBox1.Image == null) return;
            if (startPoint != System.Drawing.Point.Empty)
            {
                endPoint = e.Location;
                pictureBox1.Invalidate();
            }

        }
        private void pictureBox1_MouseUp(object sender, MouseEventArgs e)
        {

            if (!isMeasurementMode || startPoint == System.Drawing.Point.Empty) return;
            endPoint = e.Location;

            if (isLineMeasurement)
            {
                double pixelDistance = Math.Sqrt(Math.Pow(endPoint.X - startPoint.X, 2) + Math.Pow(endPoint.Y - startPoint.Y, 2));
                double realDistance = pixelDistance * pixelToMM;
                UpdateSysMessage($"Line length: {realDistance:F2} mm", Color.Green);

            }
            else if (isRectangleMeasurement)
            {

                double width = Math.Abs(endPoint.X - startPoint.X);
                double height = Math.Abs(endPoint.Y - startPoint.Y);
                double realWidth = width * pixelToMM;
                double realHeight = height * pixelToMM;
                UpdateSysMessage($"Rectangle width: {realWidth:F2} mm, height: {realHeight:F2} mm", Color.Green);

            }

            startPoint = System.Drawing.Point.Empty;
            endPoint = System.Drawing.Point.Empty;
            pictureBox1.Invalidate();

        }

        #endregion

        #region result image picture box

        private void Result_Image_MouseDown(object sender, MouseEventArgs e)
        {
            if (Result_Image.Image == null) return;

            if (isMeasurementMode)
            {
                isDrawing = true;
                startPoint = e.Location;
                return;
            }

            if (aiOcrEnabled && trainModeEnabled)
            {
                isTrainDrawing = true;
                startPoint = e.Location;
                trainRect = Rectangle.Empty;
                return;
            }

            if (aiOcrEnabled && extendModeEnabled)
            {
                isCheckDrawing = true;
                startPoint = e.Location;
                checkRect = Rectangle.Empty;
                return;
            }
        }

        private void Result_Image_MouseMove(object sender, MouseEventArgs e)
        {
            if (Result_Image.Image == null) return;

            // ===== MEASUREMENT MODE =====
            if (isMeasurementMode && isDrawing && startPoint != System.Drawing.Point.Empty)
            {
                endPoint = e.Location;
                Result_Image.Invalidate();
                return;
            }

            // ===== OCR DRAW MODE =====
            if (isTrainDrawing)
            {
                trainRect = new Rectangle(
                    Math.Min(startPoint.X, e.X),
                    Math.Min(startPoint.Y, e.Y),
                    Math.Abs(startPoint.X - e.X),
                    Math.Abs(startPoint.Y - e.Y));

                Result_Image.Invalidate();
            }

            if (isCheckDrawing)
            {
                checkRect = new Rectangle(
                    Math.Min(startPoint.X, e.X),
                    Math.Min(startPoint.Y, e.Y),
                    Math.Abs(startPoint.X - e.X),
                    Math.Abs(startPoint.Y - e.Y));

                Result_Image.Invalidate();
            }
        }

        private void Result_Image_MouseUp(object sender, MouseEventArgs e)
        {
            if (Result_Image.Image == null) return;

            // ===============================
            // MEASUREMENT MODE (UNCHANGED)
            // ===============================
            if (isMeasurementMode && startPoint != System.Drawing.Point.Empty)
            {
                endPoint = e.Location;

                if (isLineMeasurement)
                {
                    double pixelDistance = Math.Sqrt(
                        Math.Pow(endPoint.X - startPoint.X, 2) +
                        Math.Pow(endPoint.Y - startPoint.Y, 2));

                    UpdateSysMessage(
                        $"Line length: {pixelDistance * pixelToMM:F2} mm",
                        Color.Green);
                }
                else if (isRectangleMeasurement)
                {
                    double width = Math.Abs(endPoint.X - startPoint.X);
                    double height = Math.Abs(endPoint.Y - startPoint.Y);

                    UpdateSysMessage(
                        $"Rectangle width: {width * pixelToMM:F2} mm, height: {height * pixelToMM:F2} mm",
                        Color.Green);
                }

                startPoint = System.Drawing.Point.Empty;
                endPoint = System.Drawing.Point.Empty;
                isDrawing = false;
                Result_Image.Invalidate();
                return;
            }
            // ===============================
            // OCR MODE
            // ===============================
            if (!aiOcrEnabled)
                return;

            Rectangle imageRect;
            Rectangle drawnRect;

            // Determine which rectangle was drawn
            if (isTrainDrawing)
            {
                drawnRect = trainRect;
                isTrainDrawing = false;
            }
            else if (isCheckDrawing)
            {
                drawnRect = checkRect;
                isCheckDrawing = false;
            }
            else
            {
                return;
            }

            // Validate rectangle size
            if (drawnRect.Width < 5 || drawnRect.Height < 5)
            {
                trainRect = Rectangle.Empty;
                checkRect = Rectangle.Empty;
                Result_Image.Invalidate();
                return;
            }

            // Convert to image coordinates
            imageRect = TranslateToImageRect(Result_Image, drawnRect);

            if (trainModeEnabled)
            {
                using (Bitmap roiBmp =
                    ExtractRoi((Bitmap)Result_Image.Image, imageRect))
                {
                    previewText = RunOCR(roiBmp, true);
                    previewText = previewText.Trim();
                }

                if (!string.IsNullOrEmpty(previewText))
                {
                    trainedTexts.Add(previewText);
                    trainedRois.Add(imageRect);

                    UpdateSysMessage(
                        $"OCR TRAINED #{trainedTexts.Count}: {previewText}",
                        Color.LimeGreen);
                }

                UpdateSysMessage($"Detected (preview): {previewText}", Color.Orange);
            }
            else if (extendModeEnabled && trainedRois.Count > 0)
            {
                int lastIndex = trainedRois.Count - 1;
                Rectangle oldImageRoi = trainedRois[lastIndex];

                // Convert OLD ROI → PictureBox space
                Rectangle oldPbRoi =
                    TranslateToPictureBoxRect(Result_Image, oldImageRoi);

                // Merge using check rectangle (NOT currentRect!)
                Rectangle mergedPb =
                    Rectangle.Union(oldPbRoi, checkRect);

                Rectangle mergedImage =
                    TranslateToImageRect(Result_Image, mergedPb);

                Rectangle imageBounds = new Rectangle(
                    0,
                    0,
                    Result_Image.Image.Width,
                    Result_Image.Image.Height);

                mergedImage =
                    Rectangle.Intersect(mergedImage, imageBounds);

                trainedRois[lastIndex] = mergedImage;

                UpdateSysMessage(
                    $"ROI Extended → X:{mergedImage.X} Y:{mergedImage.Y} W:{mergedImage.Width} H:{mergedImage.Height}",
                    Color.DeepSkyBlue);

                extendModeEnabled = false;
                Result_Image.Cursor = Cursors.Default;
            }

            // Clear rectangles
            trainRect = Rectangle.Empty;
            checkRect = Rectangle.Empty;

            Result_Image.Invalidate();
        }

        private void Result_Image_Paint(object sender, PaintEventArgs e)
        {

            if (isMeasurementMode &&
                startPoint != System.Drawing.Point.Empty &&
                endPoint != System.Drawing.Point.Empty)
            {
                using (Pen pen = new Pen(Color.Red, 2))
                {
                    if (isLineMeasurement)
                    {
                        e.Graphics.DrawLine(pen, startPoint, endPoint);
                    }
                    else if (isRectangleMeasurement)
                    {
                        int w = Math.Abs(endPoint.X - startPoint.X);
                        int h = Math.Abs(endPoint.Y - startPoint.Y);

                        e.Graphics.DrawRectangle(
                            pen,
                            Math.Min(startPoint.X, endPoint.X),
                            Math.Min(startPoint.Y, endPoint.Y),
                            w, h);
                    }
                }
            }

            // ===============================
            // LIVE DRAW (USER DRAWING)
            // ===============================// TRAIN rectangle (yellow)
            if (isTrainDrawing && trainRect.Width > 2 && trainRect.Height > 2)
            {
                using (Pen pen = new Pen(Color.Yellow, 2))
                {
                    e.Graphics.DrawRectangle(pen, trainRect);
                }
            }

            // CHECK rectangle (cyan)
            if (isCheckDrawing && checkRect.Width > 2 && checkRect.Height > 2)
            {
                using (Pen pen = new Pen(Color.Cyan, 2))
                {
                    e.Graphics.DrawRectangle(pen, checkRect);
                }
            }

            if (aiOcrEnabled && trainedRois.Count > 0)
            {
                for (int i = 0; i < trainedRois.Count; i++)
                {
                    Rectangle pbRoi =
                        TranslateToPictureBoxRect(Result_Image, trainedRois[i]);

                    using (Pen pen = new Pen(Color.Lime, 2))
                    {
                        e.Graphics.DrawRectangle(pen, pbRoi);
                    }

                    using (Font font = new Font("Arial", 12, FontStyle.Bold))
                    {
                        e.Graphics.DrawString(
                            trainedTexts[i],
                            font,
                            Brushes.Lime,
                            pbRoi.X,
                            Math.Max(0, pbRoi.Y - 20));
                    }
                }
            }

        }

        #endregion


        private void Line_measure_CheckedChanged(object sender, EventArgs e)
        {
            if (Line_measure.Checked)
            {

                Rectangle_measure.Checked = false;

                isLineMeasurement = true;
                isRectangleMeasurement = false;

                UpdateSysMessage("Line measurement enabled. Draw a line to measure.", Color.DarkOrange);
            }

        }

        private void Rectangle_measure_CheckedChanged(object sender, EventArgs e)
        {
            if (Rectangle_measure.Checked)
            {

                Line_measure.Checked = false;

                isRectangleMeasurement = true;
                isLineMeasurement = false;

                UpdateSysMessage("Rectangle measurement enabled. Draw a rectangle to measure.", Color.DarkOrange);

            }

        }

        #endregion

        #region presence and absence

        private void TemplateMatching_btn_Click(object sender, EventArgs e)
        {
            if (Multiple_Image.Visible || Single_Image.Visible)
            {
                Multiple_Image.Visible = false;
                Single_Image.Visible = false;
                TemplateMatching_btn.Text = "Open Template Matching";
                UpdateSysMessage("Template Matching Method OFF", System.Drawing.Color.Red);
                isTemplateMatchingEnabled = false;
                TemplateMatching_btn.BackColor = Color.Green;
            }
            else
            {
                Multiple_Image.Visible = true;
                Single_Image.Visible = true;
                TemplateMatching_btn.Text = "Close Template Matching";
                UpdateSysMessage("Template Matching Mode Selection", System.Drawing.Color.Blue);
                isTemplateMatchingEnabled = true;
                TemplateMatching_btn.BackColor = Color.Red;
            }

        }

        private void TemplateMatching_btn_MouseEnter(object sender, EventArgs e)
        {
            if (TemplateMatching_btn.Text == "Open Template Matching")
            {
                TemplateMatching_btn.BackColor = Color.LightGreen;
            }
            else if (TemplateMatching_btn.Text == "Close Template Matching")
            {
                TemplateMatching_btn.BackColor = Color.LightCoral;
            }
        }
        private void TemplateMatching_btn_MouseLeave(object sender, EventArgs e)
        {
            // Revert to original color when mouse leaves the button
            if (TemplateMatching_btn.Text == "Open Template Matching")
            {
                TemplateMatching_btn.BackColor = Color.Green;
            }
            else if (TemplateMatching_btn.Text == "Close Template Matching")
            {
                TemplateMatching_btn.BackColor = Color.Red;
            }

        }
        private void Single_Image_CheckedChanged(object sender, EventArgs e)
        {
            if (Single_Image.Checked)
            {
                Multiple_Image.Checked = false;
                UpdateSysMessage("Single Template Matching selected", Color.Blue);
            }

        }

        private void Multiple_Image_CheckedChanged(object sender, EventArgs e)
        {
            if (Multiple_Image.Checked)
            {

                Single_Image.Checked = false;
                UpdateSysMessage("Multiple Template Matching selected", Color.Blue);

            }

        }

        private async void PerformTemplateMatching()
        {
            if (Original_image == null)
            {

                UpdateSysMessage("No image available for template matching.", Color.Red);
                return;
            }
            Pen greenpen = new Pen(Color.Green, 30) { Alignment = System.Drawing.Drawing2D.PenAlignment.Center };
            Pen redpen = new Pen(Color.Red, 30) { Alignment = System.Drawing.Drawing2D.PenAlignment.Center };

            string exePath = System.IO.Path.GetDirectoryName(System.Reflection.Assembly.GetEntryAssembly().Location);
            Bitmap TargetImg = (Bitmap)Original_image.Clone();
            Bitmap _bmp = (Bitmap)TargetImg.Clone();

            Mat matImage = BitmapConverter.ToMat(TargetImg);

            if (matImage.Channels() > 1)
                Cv2.CvtColor(matImage, matImage, ColorConversionCodes.BGR2GRAY);

            Mat result = new Mat();

            List<Mat> templateImages = new List<Mat>
            {
            new Mat(exePath + "\\Temp\\Reference\\Pos1_1.bmp", ImreadModes.Grayscale),
            new Mat(exePath + "\\Temp\\Reference\\Pos1_2.bmp", ImreadModes.Grayscale),
            new Mat(exePath + "\\Temp\\Reference\\Pos1_3.bmp", ImreadModes.Grayscale),
            new Mat(exePath + "\\Temp\\Reference\\Pos1_4.bmp", ImreadModes.Grayscale),
            new Mat(exePath + "\\Temp\\Reference\\Pos1_5.bmp", ImreadModes.Grayscale),
            new Mat(exePath + "\\Temp\\Reference\\Pos1_6.bmp", ImreadModes.Grayscale),
            new Mat(exePath + "\\Temp\\Reference\\Pos1_7.bmp", ImreadModes.Grayscale),
            new Mat(exePath + "\\Temp\\Reference\\Pos1_8.bmp", ImreadModes.Grayscale),
            new Mat(exePath + "\\Temp\\Reference\\Pos1_9.bmp", ImreadModes.Grayscale),
            new Mat(exePath + "\\Temp\\Reference\\Pos1_10.bmp", ImreadModes.Grayscale),
            new Mat(exePath + "\\Temp\\Reference\\Pos1_11.bmp", ImreadModes.Grayscale),
            new Mat(exePath + "\\Temp\\Reference\\Pos1_12.bmp", ImreadModes.Grayscale),
            new Mat(exePath + "\\Temp\\Reference\\Pos1_13.bmp", ImreadModes.Grayscale),
            new Mat(exePath + "\\Temp\\Reference\\Pos1_14.bmp", ImreadModes.Grayscale),
            new Mat(exePath + "\\Temp\\Reference\\Pos1_15.bmp", ImreadModes.Grayscale),
            new Mat(exePath + "\\Temp\\Reference\\Pos1_16.bmp", ImreadModes.Grayscale),
            new Mat(exePath + "\\Temp\\Reference\\Pos1_17.bmp", ImreadModes.Grayscale),
            new Mat(exePath + "\\Temp\\Reference\\Pos1_18.bmp", ImreadModes.Grayscale),
            new Mat(exePath + "\\Temp\\Reference\\Pos1_19.bmp", ImreadModes.Grayscale),
            new Mat(exePath + "\\Temp\\Reference\\Pos1_20.bmp", ImreadModes.Grayscale),
            new Mat(exePath + "\\Temp\\Reference\\Pos1_21.bmp", ImreadModes.Grayscale),
            new Mat(exePath + "\\Temp\\Reference\\Pos1_22.bmp", ImreadModes.Grayscale),
            new Mat(exePath + "\\Temp\\Reference\\Pos1_23.bmp", ImreadModes.Grayscale),
            new Mat(exePath + "\\Temp\\Reference\\Pos1_24.bmp", ImreadModes.Grayscale),
            new Mat(exePath + "\\Temp\\Reference\\Pos1_25.bmp", ImreadModes.Grayscale),
            new Mat(exePath + "\\Temp\\Reference\\Pos1_26.bmp", ImreadModes.Grayscale),
            new Mat(exePath + "\\Temp\\Reference\\Pos1_27.bmp", ImreadModes.Grayscale),
            new Mat(exePath + "\\Temp\\Reference\\Pos1_28.bmp", ImreadModes.Grayscale),
            new Mat(exePath + "\\Temp\\Reference\\Pos1_29.bmp", ImreadModes.Grayscale),
            new Mat(exePath + "\\Temp\\Reference\\Pos1_30.bmp", ImreadModes.Grayscale),
            new Mat(exePath + "\\Temp\\Reference\\Pos1_31.bmp", ImreadModes.Grayscale),
            new Mat(exePath + "\\Temp\\Reference\\Pos1_32.bmp", ImreadModes.Grayscale)
            };

            bool matchFound = false;
            double highestMatch = 0;
            Rectangle bestMatchRect = Rectangle.Empty;
            string position = "Template Matching";

            foreach (Mat templateImage in templateImages)
            {

                if (templateImage.Empty())
                    continue;

                Cv2.MatchTemplate(matImage, templateImage, result, TemplateMatchModes.CCoeffNormed);
                Cv2.MinMaxLoc(result, out double minval, out double maxval, out _, out OpenCvSharp.Point maxloc);

                if (maxval > highestMatch)
                {
                    highestMatch = maxval;
                    bestMatchRect = new Rectangle(maxloc.X, maxloc.Y, templateImage.Width, templateImage.Height);
                }

                if (maxval > 0.60)
                {
                    matchFound = true;
                }

            }
            using (Graphics g = Graphics.FromImage(TargetImg))
            {
                if (matchFound)
                    g.DrawRectangle(greenpen, bestMatchRect);
            }
            Result_Image.Image = TargetImg;
            if (matchFound)
            {

                templocatecheck = true;
                objectRect = bestMatchRect;
                UpdateSysMessage($"{position} - Matched ({(highestMatch * 100):F2}%)", System.Drawing.Color.Green);
                OK_Image.Visible = true;
                NG_Image.Visible = false;
                result_Display.Text = "Pass";
                result_Display.ForeColor = Color.Green;
                resultTimer.Start();

            }
            else
            {
                UpdateSysMessage($"{position} - Not Matched", System.Drawing.Color.Red);
                OK_Image.Visible = false;
                NG_Image.Visible = true;
                result_Display.Text = "Fail";
                result_Display.ForeColor = Color.Red;
                resultTimer.Start();

            }
            await Task.Delay(1000);
            Result_Image.Image = (Bitmap)Original_image.Clone(); // Reset

        }

        public List<OpenCvSharp.Point> MultipleTemplatematch()
        {
            List<OpenCvSharp.Point> matchedCenters = new List<OpenCvSharp.Point>();

            if (Original_image == null)
            {

                UpdateSysMessage("No image available for template matching.", Color.Red);
                return matchedCenters;

            }

            string exePath = System.IO.Path.GetDirectoryName(System.Reflection.Assembly.GetEntryAssembly().Location);
            Bitmap targetImage = (Bitmap)Original_image.Clone();
            Mat matImage = BitmapConverter.ToMat(targetImage);

            if (matImage.Channels() > 1)
                Cv2.CvtColor(matImage, matImage, ColorConversionCodes.BGR2GRAY);

            Pen greenpen = new Pen(Color.Green, 10) { Alignment = System.Drawing.Drawing2D.PenAlignment.Center };
            Graphics g = Graphics.FromImage(targetImage);

            Dictionary<string, List<string>> positionTemplates = new Dictionary<string, List<string>>
            {

            { "Pos1", new List<string> { exePath + "\\Temp\\Pos1_1.bmp", exePath + "\\Temp\\Pos1_2.bmp", exePath + "\\Temp\\Pos1_3.bmp", exePath + "\\Temp\\Pos1_4.bmp", exePath + "\\Temp\\Pos1_5.bmp", exePath + "\\Temp\\Pos1_6.bmp", exePath + "\\Temp\\Pos1_7.bmp", exePath + "\\Temp\\Pos1_8.bmp", exePath + "\\Temp\\Pos1_9.bmp",  exePath + "\\Temp\\Pos1_10.bmp", exePath + "\\Temp\\Pos1_11.bmp", exePath + "\\Temp\\Pos1_12.bmp", exePath + "\\Temp\\Pos1_13.bmp", exePath + "\\Temp\\Pos1_14.bmp",exePath + "\\Temp\\Pos1_15.bmp", exePath + "\\Temp\\Pos1_16.bmp", exePath + "\\Temp\\Pos1_17.bmp", exePath + "\\Temp\\Pos1_18.bmp"}},
            { "Pos2", new List<string> { exePath + "\\Temp\\Pos2_1.bmp", exePath + "\\Temp\\Pos2_2.bmp", exePath + "\\Temp\\Pos2_3.bmp", exePath + "\\Temp\\Pos2_4.bmp", exePath + "\\Temp\\Pos2_5.bmp", exePath + "\\Temp\\Pos2_6.bmp", exePath + "\\Temp\\Pos2_7.bmp", exePath + "\\Temp\\Pos2_8.bmp", exePath + "\\Temp\\Pos2_9.bmp",  exePath + "\\Temp\\Pos2_10.bmp", exePath + "\\Temp\\Pos2_11.bmp", exePath + "\\Temp\\Pos2_12.bmp", exePath + "\\Temp\\Pos2_13.bmp", exePath + "\\Temp\\Pos2_14.bmp",exePath + "\\Temp\\Pos2_15.bmp", exePath + "\\Temp\\Pos2_16.bmp", exePath + "\\Temp\\Pos2_17.bmp", exePath + "\\Temp\\Pos2_18.bmp"}},

            };

            bool allMatched = true;

            foreach (var position in positionTemplates)
            {
                double bestScore = 0;
                OpenCvSharp.Rect bestRect = new OpenCvSharp.Rect();
                bool positionMatched = false;

                foreach (string templatePath in position.Value)
                {
                    if (!File.Exists(templatePath)) continue;

                    Mat template = new Mat(templatePath, ImreadModes.Grayscale);
                    if (template.Empty()) continue;

                    if (matImage.Rows < template.Rows || matImage.Cols < template.Cols)
                        continue;

                    Mat result = new Mat();
                    Cv2.MatchTemplate(matImage, template, result, TemplateMatchModes.CCoeffNormed);
                    Cv2.MinMaxLoc(result, out _, out double maxVal, out _, out OpenCvSharp.Point maxLoc);

                    if (maxVal > bestScore)
                    {
                        bestScore = maxVal;
                        bestRect = new OpenCvSharp.Rect(maxLoc.X, maxLoc.Y, template.Width, template.Height);
                        if (maxVal >= 0.5)
                        {
                            positionMatched = true;
                        }

                    }

                }

                if (positionMatched)
                {
                    g.DrawRectangle(greenpen, bestRect.X, bestRect.Y, bestRect.Width, bestRect.Height);

                    // Add center point
                    int centerX = bestRect.X + bestRect.Width / 2;
                    int centerY = bestRect.Y + bestRect.Height / 2;
                    matchedCenters.Add(new OpenCvSharp.Point(centerX, centerY));

                    g.DrawString("+", new Font("Arial", 24, FontStyle.Bold), Brushes.Green, centerX - 10, centerY - 20);

                    UpdateSysMessage($"{position.Key} - Matched ({(bestScore * 100):F2}%)", Color.Green);
                }
                else
                {
                    UpdateSysMessage($"{position.Key} - Not Matched", Color.Red);
                    allMatched = false;
                }

            }

            Result_Image.Image = targetImage;
            OK_Image.Visible = allMatched;
            NG_Image.Visible = !allMatched;
            resultTimer.Start();
            return matchedCenters;

        }
        #endregion

        #region camera connection
        private void UpdateDeviceDetails(IDeviceInfo deviceInfo)
        {

            IGigEDeviceInfo gigeDevInfo = deviceInfo as IGigEDeviceInfo;
            if (gigeDevInfo == null) return;
            Model_number1.Text = deviceInfo.ModelName;
            Serial_number1.Text = deviceInfo.SerialNumber;
            Sts_1.Text = "Connected";
            uint nIp1 = (gigeDevInfo.CurrentIp & 0xff000000) >> 24;
            uint nIp2 = (gigeDevInfo.CurrentIp & 0x00ff0000) >> 16;
            uint nIp3 = (gigeDevInfo.CurrentIp & 0x0000ff00) >> 8;
            uint nIp4 = gigeDevInfo.CurrentIp & 0x000000ff;
            Ip_address_1.Text = $"{nIp1}.{nIp2}.{nIp3}.{nIp4}";
            uint nMask1 = (gigeDevInfo.CurrentSubNetMask & 0xff000000) >> 24;
            uint nMask2 = (gigeDevInfo.CurrentSubNetMask & 0x00ff0000) >> 16;
            uint nMask3 = (gigeDevInfo.CurrentSubNetMask & 0x0000ff00) >> 8;
            uint nMask4 = gigeDevInfo.CurrentSubNetMask & 0x000000ff;
            Subnet_mask_1.Text = $"{nMask1}.{nMask2}.{nMask3}.{nMask4}";
            Config_Status.Text = "Configuration Updated";

        }
        private void SetCtrlWhenOpen()
        {

            bnOpen.Enabled = false;
            bnClose.Enabled = true;
            bnStartGrab.Enabled = true;
            bnStopGrab.Enabled = false;
            bnContinuesMode.Enabled = true;
            bnContinuesMode.Checked = true;
            bnTriggerMode.Enabled = true;
            cbSoftTrigger.Enabled = false;
            bnTriggerExec.Enabled = false;
            tbExposure.Enabled = true;
            tbGain.Enabled = true;
            tbFrameRate.Enabled = true;
            cbPixelFormat.Enabled = true;
            bnGetParam.Enabled = true;
            bnSetParam.Enabled = true;

        }

        private void bnOpen_Click(object sender, EventArgs e)
        {
            try
            {

                if (deviceInfoList.Count == 0 || cbDeviceList.SelectedIndex == -1)
                {
                    ShowErrorMsg("No device, please select", 0);
                    return;
                }
                IDeviceInfo deviceInfo = deviceInfoList[cbDeviceList.SelectedIndex];
                try
                {
                    device = DeviceFactory.CreateDevice(deviceInfo);
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Create Device fail!" + ex.Message);
                    return;
                }

                int result = device.Open();
                if (result != MvError.MV_OK)
                {
                    ShowErrorMsg("Open Device fail!", result);
                    return;
                }
                if (device is IGigEDevice)
                {
                    IGigEDevice gigEDevice = device as IGigEDevice;

                    int optionPacketSize;
                    result = gigEDevice.GetOptimalPacketSize(out optionPacketSize);
                    if (result != MvError.MV_OK)
                    {
                        ShowErrorMsg("Warning: Get Packet Size failed!", result);
                    }
                    else
                    {
                        result = device.Parameters.SetIntValue("GevSCPSPacketSize", (long)optionPacketSize);
                        if (result != MvError.MV_OK)
                        {

                            ShowErrorMsg("Warning: Set Packet Size failed!", result);

                        }

                    }

                }

                device.Parameters.SetEnumValueByString("AcquisitionMode", "Continuous");
                device.Parameters.SetEnumValueByString("TriggerMode", "Off");
                SetCtrlWhenOpen();
                bnGetParam_Click(null, null);
                UpdateSysMessage("Camera connected successfully", System.Drawing.Color.Green);

            }
            catch (Exception ex)
            {

                ShowErrorMsg("Error opening the device: " + ex.Message, 0);

            }

        }

        private void SetCtrlWhenClose()
        {

            bnOpen.Enabled = true;
            bnClose.Enabled = false;
            bnStartGrab.Enabled = false;
            bnStopGrab.Enabled = false;
            bnContinuesMode.Enabled = false;
            bnTriggerMode.Enabled = false;
            cbSoftTrigger.Enabled = false;
            bnTriggerExec.Enabled = false;
            bnSaveBmp.Enabled = false;
            bnSaveJpg.Enabled = false;
            bnSaveTiff.Enabled = false;
            bnSavePng.Enabled = false;
            tbExposure.Enabled = false;
            tbGain.Enabled = false;
            tbFrameRate.Enabled = false;
            bnGetParam.Enabled = false;
            bnSetParam.Enabled = false;
            cbPixelFormat.Enabled = false;
            bnStartRecord.Enabled = false;
            bnStopRecord.Enabled = false;

        }

        private void bnClose_Click(object sender, EventArgs e)
        {
            if (isGrabbing == true)
            {
                bnStopGrab_Click(sender, e);
            }


            if (device != null)
            {
                device.Close();
                device.Dispose();
            }

            pictureBox1.Image = null;
            Result_Image = null;
            SetCtrlWhenClose();
            cbDeviceList.Items.Clear();
            UpdateTextBox("No device connected");
            UpdateSysMessage("Device disconnected.", System.Drawing.Color.Red);
            UpdateSysMessage("Ready for new connection.", System.Drawing.Color.Blue);
            bnOpen.Enabled = true;
            SetCtrlWhenClose();

        }

        private void bnContinuesMode_CheckedChanged(object sender, EventArgs e)
        {

        }
        private void bnTriggerMode_CheckedChanged(object sender, EventArgs e)
        {
            if (bnTriggerMode.Checked)
            {
                device.Parameters.SetEnumValueByString("TriggerMode", "On");


                if (cbSoftTrigger.Checked)
                {
                    device.Parameters.SetEnumValueByString("TriggerSource", "Software");
                    if (isGrabbing)
                    {
                        bnTriggerExec.Enabled = true;
                    }
                }
                else
                {
                    device.Parameters.SetEnumValueByString("TriggerSource", "Line0");
                }
                cbSoftTrigger.Enabled = true;
            }

        }
        private void SetCtrlWhenStartGrab()
        {
            bnStartGrab.Enabled = false;
            cbPixelFormat.Enabled = false;
            bnStopGrab.Enabled = true;

            if (bnTriggerMode.Checked && cbSoftTrigger.Checked)
            {
                bnTriggerExec.Enabled = true;
                tabControl1.SelectedTab = Tpg_Result;
            }

            bnSaveBmp.Enabled = true;
            bnSaveJpg.Enabled = true;
            bnSaveTiff.Enabled = true;
            bnSavePng.Enabled = true;
            bnStartRecord.Enabled = true;
            bnStopRecord.Enabled = false;

        }
        public void ReceiveThreadProcess()
        {
            int nRet;
            Graphics graphics;
            while (isGrabbing)
            {
                IFrameOut frameOut;
                nRet = device.StreamGrabber.GetImageBuffer(1000, out frameOut);
                if (MvError.MV_OK == nRet)
                {
                    Original_image = frameOut.Image.ToBitmap();

                    if (isRecord)
                    {
                        device.VideoRecorder.InputOneFrame(frameOut.Image);
                    }

                    lock (saveImageLock)
                    {
                        try
                        {
                            frameForSave = frameOut.Clone() as IFrameOut;
                        }
                        catch (Exception e)
                        {
                            MessageBox.Show("IFrameOut.Clone failed, " + e.Message);
                            return;
                        }

                    }

#if !GDI_RENDER
                    device.ImageRender.DisplayOneFrame(pictureBox1.Handle, frameOut.Image);
#else
                    // 使用GDI绘制图像
                    try
                    {
                        using (Bitmap bitmap = frameOut.Image.ToBitmap())
                        {
                            if (graphics == null)
                            {
                                graphics = pictureBox1.CreateGraphics();
                            }

                            Rectangle srcRect = new Rectangle(0, 0, bitmap.Width, bitmap.Height);
                            Rectangle dstRect = new Rectangle(0, 0, pictureBox1.Width, pictureBox1.Height);
                            graphics.DrawImage(bitmap, dstRect, srcRect, GraphicsUnit.Pixel);
                        }
                    }
                    catch (Exception e)
                    {
                        device.StreamGrabber.FreeImageBuffer(frameOut);
                        MessageBox.Show(e.Message);
                        return;
                    }
#endif
                    device.StreamGrabber.FreeImageBuffer(frameOut);
                }
                else
                {
                    if (bnTriggerMode.Checked)
                    {
                        Thread.Sleep(5);
                    }

                }

            }

        }

        private void bnStartGrab_Click(object sender, EventArgs e)
        {
            try
            {
                if (device == null)
                {
                    MessageBox.Show("Device is not initialized. Please check the setup.", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }

                if (device.StreamGrabber == null)
                {
                    MessageBox.Show("StreamGrabber is not initialized. Please check the device configuration.", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }
                isGrabbing = true;
                receiveThread = new Thread(ReceiveThreadProcess);
                receiveThread.Start();

                int result = device.StreamGrabber.StartGrabbing();
                if (result != MvError.MV_OK)
                {
                    isGrabbing = false;
                    receiveThread.Join();
                    ShowErrorMsg("Start Grabbing Fail!", result);
                    return;
                }

                SetCtrlWhenStartGrab();
                bnStartGrab.Enabled = false;
                bnStopGrab.Enabled = true;
                UpdateSysMessage("Live feed started", System.Drawing.Color.Green);

            }
            catch (Exception ex)
            {

                MessageBox.Show("Start thread failed!, " + ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);

            }

        }

        private void cbSoftTrigger_CheckedChanged(object sender, EventArgs e)
        {
            if (cbSoftTrigger.Checked)
            {
                device.Parameters.SetEnumValueByString("TriggerSource", "Software");
                if (isGrabbing)
                {
                    bnTriggerExec.Enabled = true;
                }
            }
            else
            {
                device.Parameters.SetEnumValueByString("TriggerSource", "Line0");
                bnTriggerExec.Enabled = false;

            }

        }

        private void bnTriggerExec_Click(object sender, EventArgs e)
        {

            int result = device.Parameters.SetCommandValue("TriggerSoftware");
            if (result != MvError.MV_OK)
            {
                ShowErrorMsg("Trigger Software Fail!", result);
            }


            UpdateSysMessage("Trigger executed successfully", System.Drawing.Color.Green);
            if (Single_Image.Checked)
            {
                PerformTemplateMatching();
            }
            else if (Multiple_Image.Checked)
            {
                MultipleTemplatematch();
            }

        }

        private void SetCtrlWhenStopGrab()
        {

            bnStartGrab.Enabled = true;
            cbPixelFormat.Enabled = true;
            bnStopGrab.Enabled = false;
            bnTriggerExec.Enabled = false;
            bnSaveBmp.Enabled = false;
            bnSaveJpg.Enabled = false;
            bnSaveTiff.Enabled = false;
            bnSavePng.Enabled = false;
            bnStartRecord.Enabled = false;
            bnStopRecord.Enabled = false;

        }
        private void bnStopGrab_Click(object sender, EventArgs e)
        {

            if (isRecord)
            {
                bnStopRecord_Click(sender, e);
            }
            isGrabbing = false;
            receiveThread.Join();
            int result = device.StreamGrabber.StopGrabbing();
            if (result != MvError.MV_OK)
            {
                ShowErrorMsg("Stop Grabbing Fail!", result);
            }

            SetCtrlWhenStopGrab();

        }

        private void GetTriggerMode()
        {
            IEnumValue enumValue;
            int result = device.Parameters.GetEnumValue("TriggerMode", out enumValue);
            if (result == MvError.MV_OK)
            {
                if (enumValue.CurEnumEntry.Symbolic == "On")
                {
                    bnTriggerMode.Checked = true;
                    bnContinuesMode.Checked = false;

                    result = device.Parameters.GetEnumValue("TriggerSource", out enumValue);
                    if (result == MvError.MV_OK)
                    {

                        if (enumValue.CurEnumEntry.Symbolic == "TriggerSoftware")
                        {
                            cbSoftTrigger.Enabled = true;
                            cbSoftTrigger.Checked = true;
                            if (isGrabbing)
                            {
                                bnTriggerExec.Enabled = true;
                            }

                        }

                    }

                }
                else
                {
                    bnContinuesMode.Checked = true;
                    bnTriggerMode.Checked = false;
                }
            }
        }
        private void bnGetParam_Click(object sender, EventArgs e)
        {
            GetTriggerMode();

            IFloatValue floatValue;
            int result = device.Parameters.GetFloatValue("ExposureTime", out floatValue);
            if (result == MvError.MV_OK)
            {
                tbExposure.Text = floatValue.CurValue.ToString("F1");
            }

            result = device.Parameters.GetFloatValue("Gain", out floatValue);
            if (result == MvError.MV_OK)
            {
                tbGain.Text = floatValue.CurValue.ToString("F1");
            }

            result = device.Parameters.GetFloatValue("ResultingFrameRate", out floatValue);
            if (result == MvError.MV_OK)
            {
                tbFrameRate.Text = floatValue.CurValue.ToString("F1");
            }

            cbPixelFormat.Items.Clear();
            IEnumValue enumValue;
            result = device.Parameters.GetEnumValue("PixelFormat", out enumValue);
            if (result == MvError.MV_OK)
            {
                foreach (var item in enumValue.SupportEnumEntries)
                {
                    cbPixelFormat.Items.Add(item.Symbolic);
                    if (item.Symbolic == enumValue.CurEnumEntry.Symbolic)
                    {
                        cbPixelFormat.SelectedIndex = cbPixelFormat.Items.Count - 1;

                    }
                }
            }
        }
        private void bnSetParam_Click(object sender, EventArgs e)
        {
            try
            {
                float.Parse(tbExposure.Text);
                float.Parse(tbGain.Text);
                float.Parse(tbFrameRate.Text);
            }
            catch
            {
                ShowErrorMsg("Please enter correct type!", 0);
                return;
            }

            device.Parameters.SetEnumValue("ExposureAuto", 0);
            int result = device.Parameters.SetFloatValue("ExposureTime", float.Parse(tbExposure.Text));
            if (result != MvError.MV_OK)
            {
                ShowErrorMsg("Set Exposure Time Fail!", result);
            }

            device.Parameters.SetEnumValue("GainAuto", 0);
            result = device.Parameters.SetFloatValue("Gain", float.Parse(tbGain.Text));
            if (result != MvError.MV_OK)
            {
                ShowErrorMsg("Set Gain Fail!", result);
            }

            result = device.Parameters.SetBoolValue("AcquisitionFrameRateEnable", true);
            if (result != MvError.MV_OK)
            {
                ShowErrorMsg("Set AcquisitionFrameRateEnable Fail!", result);
            }
            else
            {
                result = device.Parameters.SetFloatValue("AcquisitionFrameRate", float.Parse(tbFrameRate.Text));
                if (result != MvError.MV_OK)
                {
                    ShowErrorMsg("Set Frame Rate Fail!", result);
                }

            }

        }

        private void Form1_FormClosing(object sender, FormClosingEventArgs e)
        {
            bnClose_Click(sender, e);

            SDKSystem.Finalize();
        }

        private void cbPixelFormat_SelectionChangeCommitted(object sender, EventArgs e)
        {
            int result = device.Parameters.SetEnumValueByString("PixelFormat", cbPixelFormat.Text);
            if (result != MvError.MV_OK)
            {
                ShowErrorMsg("Set PixelFormat failed!", result);
            }

        }

        #endregion


        #region save image
        private int SaveImage(ImageFormatInfo imageFormatInfo)
        {
            if (frameForSave == null)
            {
                throw new Exception("No valid image");
            }

            if (string.IsNullOrEmpty(selectedFolderPath))
            {
                throw new Exception("Please select a folder first.");
            }

            string fileName = "Image_w" + frameForSave.Image.Width.ToString() +
                              "_h" + frameForSave.Image.Height.ToString() +
                              "_fn" + frameForSave.FrameNum.ToString() +
                              "." + imageFormatInfo.FormatType.ToString().ToLower();

            string imagePath = Path.Combine(selectedFolderPath, fileName);

            lock (saveImageLock)
            {
                return device.ImageSaver.SaveImageToFile(imagePath, frameForSave.Image, imageFormatInfo, CFAMethod.Equilibrated);
            }
        }

        private void bnSaveBmp_Click(object sender, EventArgs e)
        {
            int result;
            try
            {
                ImageFormatInfo imageFormatInfo = new ImageFormatInfo();
                imageFormatInfo.FormatType = ImageFormatType.Bmp;

                result = SaveImage(imageFormatInfo);
                if (result != MvError.MV_OK)
                {
                    ShowErrorMsg("Save Image Fail!", result);
                    return;
                }
                else
                {
                    ShowErrorMsg("Save Image Succeed!", 0);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Save Image Failed, " + ex.Message);
                return;
            }
        }
        private void bnSaveJpg_Click(object sender, EventArgs e)
        {
            int result;
            try
            {
                ImageFormatInfo imageFormatInfo;
                imageFormatInfo.FormatType = ImageFormatType.Jpeg;
                imageFormatInfo.JpegQuality = 80;

                result = SaveImage(imageFormatInfo);
                if (result != MvError.MV_OK)
                {
                    ShowErrorMsg("Save Image Fail!", result);
                    return;
                }
                else
                {
                    ShowErrorMsg("Save Image Succeed!", 0);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Save Image Failed, " + ex.Message);
                return;

            }

        }

        private void bnSavePng_Click(object sender, EventArgs e)
        {
            int result;
            try
            {
                ImageFormatInfo imageFormatInfo = new ImageFormatInfo();
                imageFormatInfo.FormatType = ImageFormatType.Png;

                result = SaveImage(imageFormatInfo);
                if (result != MvError.MV_OK)
                {
                    ShowErrorMsg("Save Image Fail!", result);
                    return;
                }
                else
                {
                    ShowErrorMsg("Save Image Succeed!", 0);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Save Image Failed, " + ex.Message);
                return;
            }

        }
        private void bnSaveTiff_Click(object sender, EventArgs e)
        {
            int result;
            try
            {
                ImageFormatInfo imageFormatInfo = new ImageFormatInfo();
                imageFormatInfo.FormatType = ImageFormatType.Tiff;

                result = SaveImage(imageFormatInfo);
                if (result != MvError.MV_OK)
                {
                    ShowErrorMsg("Save Image Fail!", result);
                    return;
                }
                else
                {
                    ShowErrorMsg("Save Image Succeed!", 0);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Save Image Failed, " + ex.Message);
                return;
            }

        }

        #endregion

        /// <summary>
        /// Get Trigger Mode
        /// </summary>

        #region record
        private void SetCtrlWhenStartRecord()
        {
            bnStartRecord.Enabled = false;
            bnStopRecord.Enabled = true;
        }
        private void bnStartRecord_Click(object sender, EventArgs e)
        {
            if (false == isGrabbing)
            {
                ShowErrorMsg("Not Start Grabbing", 0);
                return;
            }
            IIntValue intValue;
            IEnumValue enumValue;
            uint width;
            uint height;
            MvGvspPixelType pixelType;
            int result;
            result = device.Parameters.GetIntValue("Width", out intValue);
            if (result != MvError.MV_OK)
            {
                ShowErrorMsg("Get Width failed!", result);
                return;
            }
            width = (uint)intValue.CurValue;

            result = device.Parameters.GetIntValue("Height", out intValue);
            if (result != MvError.MV_OK)
            {
                ShowErrorMsg("Get Height failed!", result);
                return;
            }
            height = (uint)intValue.CurValue;

            result = device.Parameters.GetEnumValue("PixelFormat", out enumValue);
            if (result != MvError.MV_OK)
            {
                ShowErrorMsg("Get PixelFormat failed!", result);
                return;
            }
            pixelType = (MvGvspPixelType)enumValue.CurEnumEntry.Value;
            RecordParam recordParam;
            recordParam.Width = width;
            recordParam.Height = height;
            recordParam.PixelType = pixelType;
            recordParam.FrameRate = float.Parse(tbFrameRate.Text);
            recordParam.BitRate = 1000;
            recordParam.FormatType = VideoFormatType.AVI;
            result = device.VideoRecorder.StartRecord("./Record.avi", recordParam);
            if (result != MvError.MV_OK)
            {
                ShowErrorMsg("Start Record Fail!", result);
                return;
            }
            isRecord = true;
            SetCtrlWhenStartRecord();
        }
        private void SetCtrlWhenStopRecord()
        {
            bnStartRecord.Enabled = true;
            bnStopRecord.Enabled = false;
        }

        private void bnStopRecord_Click(object sender, EventArgs e)
        {
            if (false == isGrabbing)
            {
                ShowErrorMsg("Not Start Grabbing", 0);
                return;
            }
            int result = device.VideoRecorder.StopRecord();
            if (result != MvError.MV_OK)
            {
                ShowErrorMsg("Stop Record Fail!", result);
            }
            isRecord = false;
            SetCtrlWhenStopRecord();

        }
        #endregion



        private void Form1_Load(object sender, EventArgs e)
        {

            tabControl1.SizeMode = TabSizeMode.Fixed;
            tabControl1.ItemSize = new System.Drawing.Size(70, 30);
            tabControl1.Appearance = TabAppearance.Normal;
            tabControl1.Alignment = TabAlignment.Top;
            tabControl1.DrawMode = TabDrawMode.OwnerDrawFixed;
            this.panel1.Paint += new PaintEventHandler(panel1_Paint);
            this.tabPage1.Paint += new PaintEventHandler(tabPage1_Paint);
            this.panel3.Paint += new PaintEventHandler(panel3_Paint);
            this.tabPage2.Paint += new PaintEventHandler(tabPage2_Paint);
            this.tabPage3.Paint += new PaintEventHandler(tabPage3_Paint);
            this.tabPage4.Paint += new PaintEventHandler(tabPage4_Paint);
            this.tabPage6.Paint += new PaintEventHandler(tabPage6_Paint);
            this.ipSet_panel.Paint += new PaintEventHandler(ipSet_panel_Paint);
            this.Tpg_IpConfig.Paint += new PaintEventHandler(Tpg_IpConfig_Paint);
            this.tabControl1.DrawItem += new DrawItemEventHandler(tabControl1_DrawItem);
            this.tabPage5.Paint += new PaintEventHandler(tabPage5_Paint);

            ImageList imgList = new ImageList();
            imgList.ImageSize = new System.Drawing.Size(24, 24);
            try
            {
                imgList.Images.Add(Image.FromFile(@"D:\Sonali\logo\Home.png"));
                imgList.Images.Add(Image.FromFile(@"D:\Sonali\logo\Save.png"));
                imgList.Images.Add(Image.FromFile(@"D:\Sonali\logo\Parameter.png"));
                imgList.Images.Add(Image.FromFile(@"D:\Sonali\logo\Task.png"));
                imgList.Images.Add(Image.FromFile(@"D:\Sonali\logo\Filter.png"));
                imgList.Images.Add(Image.FromFile(@"D:\Sonali\logo\Auto.png"));

            }
            catch (Exception ex)
            {
                MessageBox.Show("Image Load Error: " + ex.Message);
            }

            tabControl1.ImageList = imgList;
            tabPage1.ImageIndex = 0;
            tabPage2.ImageIndex = 1;
            tabPage3.ImageIndex = 2;
            tabPage4.ImageIndex = 3;
            tabPage5.ImageIndex = 4;
            tabPage6.ImageIndex = 5;
            dataGridView1.Columns[0].Width = 100;  // S.No - small
            dataGridView1.Columns[1].Width = 150;  // Date
            dataGridView1.Columns[2].Width = 150;  // Time
            dataGridView1.Columns[3].Width = 700;  // Message - large
            dataGridView1.Columns[4].Width = 200;  // Result
            dataGridView1.Columns[5].Width = 150;
            resultTimer = new Timer();
            resultTimer.Interval = 2000;
            resultTimer.Tick += ResultTimer_Tick;
            autoTriggerTimer = new Timer();
            autoTriggerTimer.Interval = 5000;
            autoTriggerTimer.Tick += AutoTriggerTimer_Tick;

        }

        private void ResultTimer_Tick(object sender, EventArgs e)
        {
            resultTimer.Stop();
            OK_Image.Visible = false;
            NG_Image.Visible = false;
            result_Display.Text = "";

        }

        private void tabControl1_DrawItem(object sender, DrawItemEventArgs e)
        {
            TabPage tabPage = tabControl1.TabPages[e.Index];
            Rectangle tabBounds = tabControl1.GetTabRect(e.Index);

            bool isSelected = (tabControl1.SelectedIndex == e.Index);
            Color bgColor = isSelected ? Color.LightSteelBlue : SystemColors.Control;

            using (Brush brush = new SolidBrush(bgColor))
                e.Graphics.FillRectangle(brush, tabBounds);

            Image icon = tabControl1.ImageList?.Images[tabPage.ImageIndex];
            if (icon != null)
            {

            }
            e.Graphics.DrawImage(icon, tabBounds.Left + (tabBounds.Width - icon.Width) / 2, tabBounds.Top + (tabBounds.Height - icon.Height) / 2, icon.Width, icon.Height);

        }

        private void Tpg_IpConfig_Paint(object sender, PaintEventArgs e)
        {
            using (LinearGradientBrush brush = new LinearGradientBrush(
                Tpg_IpConfig.ClientRectangle,
                Color.LightCyan,
                Color.LightSteelBlue,
                LinearGradientMode.Vertical))
            {
                e.Graphics.FillRectangle(brush, Tpg_IpConfig.ClientRectangle);

            }

        }
        private void panel3_Paint(object sender, PaintEventArgs e)
        {
            using (System.Drawing.Drawing2D.LinearGradientBrush brush =
        new System.Drawing.Drawing2D.LinearGradientBrush(panel3.ClientRectangle,
                                                         Color.LightBlue,
                                                         Color.SteelBlue,
                                                         90F))
            {
                e.Graphics.FillRectangle(brush, panel3.ClientRectangle);
            }

        }
        private void tabPage4_Paint(object sender, PaintEventArgs e)
        {
            using (LinearGradientBrush brush = new LinearGradientBrush(
                tabPage2.ClientRectangle,
                Color.SkyBlue,
                Color.LightCyan,
                90F)
            {
            })
            {
                e.Graphics.FillRectangle(brush, tabPage2.ClientRectangle);
            }

        }
        private void tabPage5_Paint(object sender, PaintEventArgs e)
        {
            using (LinearGradientBrush brush = new LinearGradientBrush(
                tabPage2.ClientRectangle,
                Color.LightSteelBlue,
                Color.AliceBlue,
                90F))
            {
                e.Graphics.FillRectangle(brush, tabPage2.ClientRectangle);
            }

        }

        private void tabPage2_Paint(object sender, PaintEventArgs e)
        {
            using (LinearGradientBrush brush = new LinearGradientBrush(
                tabPage3.ClientRectangle,
                Color.SteelBlue,
                Color.LightSteelBlue,
                90F))
            {
                e.Graphics.FillRectangle(brush, tabPage3.ClientRectangle);
            }

        }
        private void tabPage3_Paint(object sender, PaintEventArgs e)
        {
            using (LinearGradientBrush brush = new LinearGradientBrush(
                tabPage4.ClientRectangle,
                Color.CornflowerBlue,
                Color.PowderBlue,
                90F))
            {
                e.Graphics.FillRectangle(brush, tabPage4.ClientRectangle);
            }
        }
        private void tabPage1_Paint(object sender, PaintEventArgs e)
        {

            Graphics g = e.Graphics;
            Rectangle rect = this.tabPage1.ClientRectangle;
            using (LinearGradientBrush brush = new LinearGradientBrush(
                rect,
                Color.SteelBlue,
                Color.LightSkyBlue,
                LinearGradientMode.Vertical))
            {
                g.FillRectangle(brush, rect);

            }

        }

        private void tabPage6_Paint(object sender, PaintEventArgs e)
        {
            using (LinearGradientBrush brush = new LinearGradientBrush(
        tabPage6.ClientRectangle,
        Color.LightSkyBlue,
        Color.PowderBlue,
        90F))
            {
                e.Graphics.FillRectangle(brush, tabPage6.ClientRectangle);

            }

        }
        private void ipSet_panel_Paint(object sender, PaintEventArgs e)
        {
            using (LinearGradientBrush brush = new LinearGradientBrush(
                ipSet_panel.ClientRectangle,
                Color.AliceBlue,
                Color.LightSkyBlue,
                90F))
            {

                e.Graphics.FillRectangle(brush, ipSet_panel.ClientRectangle);

            }

        }
        private void panel1_Paint(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Rectangle rect = this.panel1.ClientRectangle;
            g.Clear(this.panel1.Parent.BackColor);
            using (LinearGradientBrush brush = new LinearGradientBrush(
                rect,
                Color.White,
                Color.LightSteelBlue,
                LinearGradientMode.Horizontal))
            {

                g.FillRectangle(brush, rect);

            }

        }
        private void APP_CLOSE_Click(object sender, EventArgs e)
        {
            Application.Exit();
        }

        private void UpdateTextBox(string text)
        {

            textBox1.Text = text;

            if (!string.IsNullOrEmpty(text))
            {
                textBox1.Visible = true;
            }
            else
            {
                textBox1.Visible = false;
            }

        }

        private void Refresh_btn_Click(object sender, EventArgs e)
        {

            try
            {
                ipTextBox.Text = updatedIp;
                subnetTextBox.Text = updatedSubnet;
                gatewayTextBox.Text = updatedGateway;

                ShowErrorMsg("Refresh Complete!", 0);
            }
            catch (Exception ex)
            {
                ShowErrorMsg($"Error: {ex.Message}", 0);
            }

        }
        private long ConvertBytesToLong(byte[] bytes)
        {

            if (bytes.Length != 4)
                throw new ArgumentException("Invalid byte array length for IP address");

            return (long)((bytes[0] << 24) | (bytes[1] << 16) | (bytes[2] << 8) | bytes[3]);

        }

        private void setButton_Click(object sender, EventArgs e)
        {

            if (deviceInfoList.Count == 0)
            {
                ShowErrorMsg("No Device", 0);
                return;
            }

            IPAddress clsIpAddr;
            if (!IPAddress.TryParse(ipTextBox.Text, out clsIpAddr))
            {
                ShowErrorMsg("Please enter a valid IP", 0);
                return;
            }
            long nIp = ConvertBytesToLong(clsIpAddr.GetAddressBytes());

            IPAddress clsSubMask;
            if (!IPAddress.TryParse(subnetTextBox.Text, out clsSubMask))
            {
                ShowErrorMsg("Please enter a valid Subnet Mask", 0);
                return;
            }
            long nSubMask = ConvertBytesToLong(clsSubMask.GetAddressBytes());

            IPAddress clsDefaultWay;
            if (!IPAddress.TryParse(gatewayTextBox.Text, out clsDefaultWay))
            {
                ShowErrorMsg("Please enter a valid Gateway", 0);
                return;
            }
            long nDefaultWay = ConvertBytesToLong(clsDefaultWay.GetAddressBytes());

            if (deviceInfoList == null || deviceInfoList.Count == 0 || deviceInfoList[cbDeviceList.SelectedIndex] == null)
            {
                return;
            }

            int ret = MvError.MV_OK;

            device = DeviceFactory.CreateDevice(deviceInfoList[cbDeviceList.SelectedIndex]);
            IGigEDevice gigeDevice = device as IGigEDevice;

            bool accessible = DeviceEnumerator.IsDeviceAccessible(deviceInfoList[cbDeviceList.SelectedIndex], DeviceAccessMode.AccessExclusive);
            if (accessible)
            {
                ret = gigeDevice.SetIpConfig(IpConfigType.Static);
                if (MvError.MV_OK != ret)
                {
                    ShowErrorMsg("Set IP config failed", ret);
                    gigeDevice.Dispose();
                    device = null;
                    return;
                }

                ret = gigeDevice.ForceIp((uint)(nIp), (uint)(nSubMask), (uint)(nDefaultWay));
                if (MvError.MV_OK != ret)
                {
                    ShowErrorMsg("Force IP failed", ret);
                    gigeDevice.Dispose();
                    device = null;
                    return;
                }

            }
            else
            {
                ret = gigeDevice.ForceIp((uint)(nIp), (uint)(nSubMask), (uint)(nDefaultWay));
                if (MvError.MV_OK != ret)
                {
                    ShowErrorMsg("Force IP failed", ret);
                    gigeDevice.Dispose();
                    device = null;
                    return;
                }
                gigeDevice.Dispose();

                IDeviceInfo deviceInfo = deviceInfoList[cbDeviceList.SelectedIndex];
                IGigEDeviceInfo gigeDevInfo = deviceInfo as IGigEDeviceInfo;

                uint nIp1 = ((gigeDevInfo.NetExport & 0xff000000) >> 24);
                uint nIp2 = ((gigeDevInfo.NetExport & 0x00ff0000) >> 16);
                uint nIp3 = ((gigeDevInfo.NetExport & 0x0000ff00) >> 8);
                uint nIp4 = (gigeDevInfo.NetExport & 0x000000ff);
                string netExportIp = $"{nIp1}.{nIp2}.{nIp3}.{nIp4}";

                // Recreate handle and set to static IP mode
                device = DeviceFactory.CreateDeviceByIp(ipTextBox.Text, netExportIp);
                if (device == null)
                {
                    ShowErrorMsg("Create handle failed", 0);
                    return;
                }
                gigeDevice = device as IGigEDevice;
                ret = gigeDevice.SetIpConfig(IpConfigType.Static);
                if (MvError.MV_OK != ret)
                {
                    ShowErrorMsg("Set IP config failed", ret);
                    gigeDevice.Dispose();
                    device = null;
                    return;
                }

            }

            updatedIp = ipTextBox.Text;
            updatedSubnet = subnetTextBox.Text;
            updatedGateway = gatewayTextBox.Text;

            ShowErrorMsg("IP Set Successfully!", 0);

        }

        private void pictureBox27_Click(object sender, EventArgs e)
        {
            ipSet_panel.Visible = false;
        }

        private void cbDeviceList_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (cbDeviceList.SelectedItem != null)
            {

                UpdateTextBox(cbDeviceList.SelectedItem.ToString());
                UpdateSysMessage($"Device selected: {cbDeviceList.SelectedItem}", System.Drawing.Color.Green);

            }
            else
            {
                UpdateTextBox("No device connected");

            }

            IDeviceInfo deviceInfo = deviceInfoList[cbDeviceList.SelectedIndex];
            IGigEDeviceInfo gigeDevInfo = deviceInfo as IGigEDeviceInfo;

            UInt32 nNetIp1 = (gigeDevInfo.NetExport & 0xFF000000) >> 24;
            UInt32 nNetIp2 = (gigeDevInfo.NetExport & 0x00FF0000) >> 16;
            UInt32 nNetIp3 = (gigeDevInfo.NetExport & 0x0000FF00) >> 8;
            UInt32 nNetIp4 = (gigeDevInfo.NetExport & 0x000000FF);


            uint nIp1 = ((gigeDevInfo.CurrentIp & 0xff000000) >> 24);
            uint nIp2 = ((gigeDevInfo.CurrentIp & 0x00ff0000) >> 16);
            uint nIp3 = ((gigeDevInfo.CurrentIp & 0x0000ff00) >> 8);
            uint nIp4 = (gigeDevInfo.CurrentIp & 0x000000ff);

            rangeLabel.Text = nNetIp1.ToString() + "." + nNetIp2.ToString() + "." + nNetIp3.ToString() + "."
            + "0" + "~" + nNetIp1.ToString() + "." + nNetIp2.ToString() + "." + nNetIp3.ToString() + "." + "255";

            ipTextBox.Text = nIp1.ToString() + "." + nIp2.ToString() + "." + nIp3.ToString() + "." + nIp4.ToString();

            nIp1 = (gigeDevInfo.CurrentSubNetMask & 0xFF000000) >> 24;
            nIp2 = (gigeDevInfo.CurrentSubNetMask & 0x00FF0000) >> 16;
            nIp3 = (gigeDevInfo.CurrentSubNetMask & 0x0000FF00) >> 8;
            nIp4 = (gigeDevInfo.CurrentSubNetMask & 0x000000FF);

            subnetTextBox.Text = nIp1.ToString() + "." + nIp2.ToString() + "." + nIp3.ToString() + "." + nIp4.ToString();

            nIp1 = (gigeDevInfo.DefultGateWay & 0xFF000000) >> 24;
            nIp2 = (gigeDevInfo.DefultGateWay & 0x00FF0000) >> 16;
            nIp3 = (gigeDevInfo.DefultGateWay & 0x0000FF00) >> 8;
            nIp4 = (gigeDevInfo.DefultGateWay & 0x000000FF);

            gatewayTextBox.Text = nIp1.ToString() + "." + nIp2.ToString() + "." + nIp3.ToString() + "." + nIp4.ToString();

        }

        private void Offline_btn_Click(object sender, EventArgs e)
        {
            using (OpenFileDialog openFileDialog = new OpenFileDialog())
            {

                openFileDialog.Filter = "Image Files (*.bmp;*.jpg;*.png)|*.bmp;*.jpg;*.png";
                openFileDialog.InitialDirectory = @"C:\DATA";

                if (openFileDialog.ShowDialog() == DialogResult.OK)
                {
                    string selectedImagePath = openFileDialog.FileName;

                    Bitmap offlineImage = new Bitmap(selectedImagePath);

                    pictureBox1.SizeMode = PictureBoxSizeMode.Zoom;
                    pictureBox1.Image?.Dispose();
                    pictureBox1.Image = (Bitmap)offlineImage.Clone();  // Show unmodified image

                    Original_image = offlineImage;

                    Bitmap clonedImage = (Bitmap)offlineImage.Clone();
                    PerformCircleMeasurement(clonedImage);  // This will show image with green circles

                    UpdateSysMessage($"Offline image loaded: {selectedImagePath}", Color.Blue);

                }

            }

        }

        private void ProcessCapture()
        {
            if (Original_image != null)
            {
                // Initially default to result tab
                TabPage tabToShow = Tpg_Result;

                Result_Image.Image = Original_image;
                UpdateSysMessage("Captured Image Displayed", Color.Green);

                if (isTemplateMatchingEnabled)
                {
                    if (Single_Image.Checked)
                    {
                        PerformTemplateMatching();
                    }
                    else if (Multiple_Image.Checked)
                    {
                        MultipleTemplatematch();
                    }

                }

                if (isCircleMeasurementEnabled)
                {
                    PerformCircleMeasurement(Original_image);
                    UpdateSysMessage("Circle Measurement completed.", Color.MediumPurple);
                }

                if (isCoordinateDetectionEnabled)
                {
                    PerformCoordinateDetection(Original_image);
                }

                if (isROIMatchingActive)
                {
                    PerformROIMatching();
                }

                if (isOCRRequested)
                {
                    string ocrText = PerformOCR();
                    Txt_ExctOCR.Text = ocrText;
                    UpdateSysMessage("OCR Completed", Color.DarkGreen);

                    tabToShow = tabPage7; // Switch to OCR tab if used
                }

                // Finally switch tab only once
                tabControl2.SelectedTab = tabToShow;

                if (aiOcrEnabled && trainedRois.Count > 0)
                {
                    bool allPassed = true;

                    for (int i = 0; i < trainedRois.Count; i++)
                    {
                        using (Bitmap searchArea =
                            ExtractRoi((Bitmap)Result_Image.Image, trainedRois[i]))
                        {
                            bool found =
                                SimpleOCRSearch(searchArea, trainedTexts[i]);

                            if (!found)
                            {
                                allPassed = false;
                                break;
                            }
                        }
                    }

                    if (allPassed)
                    {
                        result_Display.Text = "OCR PASS";
                        result_Display.ForeColor = Color.LimeGreen;
                        OK_Image.Visible = true;
                        NG_Image.Visible = false;

                        UpdateSysMessage(
                            $"OCR MULTI CHECK → Zones:{trainedRois.Count} | PASS",
                            Color.LimeGreen);
                    }
                    else
                    {
                        result_Display.Text = "OCR FAIL";
                        result_Display.ForeColor = Color.Red;
                        OK_Image.Visible = false;
                        NG_Image.Visible = true;

                        UpdateSysMessage(
                            $"OCR MULTI CHECK → Zones:{trainedRois.Count} | FAIL",
                            Color.Red);
                    }
                }
            }
            else
            {
                MessageBox.Show("No image captured to display!", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void Btn_Capture_Click(object sender, EventArgs e)
        {
            ProcessCapture();
        }

        private Bitmap ExtractRoi(Bitmap src, Rectangle r)
        {
            Bitmap roi = new Bitmap(r.Width, r.Height);
            using (Graphics g = Graphics.FromImage(roi))
            {
                g.DrawImage(src,
                    new Rectangle(0, 0, r.Width, r.Height),
                    r,
                    GraphicsUnit.Pixel);
            }
            return roi;
        }




        //private string DetectOCR_FromRect(Bitmap image, Rectangle roi)
        //{
        //    Rectangle safeRoi = Rectangle.Intersect(
        //        roi,
        //        new Rectangle(0, 0, image.Width, image.Height));

        //    if (safeRoi.Width <= 0 || safeRoi.Height <= 0)
        //        return "";

        //    // 🔥 SCALE UP ROI (2x)
        //    Bitmap roiImage = new Bitmap(safeRoi.Width * 2, safeRoi.Height * 2);

        //    using (Graphics g = Graphics.FromImage(roiImage))
        //    {
        //        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        //        g.DrawImage(
        //            image,
        //            new Rectangle(0, 0, roiImage.Width, roiImage.Height),
        //            safeRoi,
        //            GraphicsUnit.Pixel);
        //    }
        //    roiImage.Save(@"D:\ocr_input.png");
        //    return RunOCR(roiImage);
        //}

        private Rectangle TranslateToImageRect(PictureBox pb, Rectangle pbRect)
        {
            if (pb.Image == null) return Rectangle.Empty;

            float imageAspect = (float)pb.Image.Width / pb.Image.Height;
            float boxAspect = (float)pb.Width / pb.Height;

            float scale;
            int offsetX = 0, offsetY = 0;

            if (imageAspect > boxAspect)
            {
                scale = (float)pb.Image.Width / pb.Width;
                offsetY = (int)((pb.Height - pb.Image.Height / scale) / 2);
            }
            else
            {
                scale = (float)pb.Image.Height / pb.Height;
                offsetX = (int)((pb.Width - pb.Image.Width / scale) / 2);
            }

            int x = (int)((pbRect.X - offsetX) * scale);
            int y = (int)((pbRect.Y - offsetY) * scale);
            int w = (int)(pbRect.Width * scale);
            int h = (int)(pbRect.Height * scale);

            return Rectangle.Intersect(
                new Rectangle(x, y, w, h),
                new Rectangle(0, 0, pb.Image.Width, pb.Image.Height)
            );
        }



        #region OCR
        private List<(string Text, Rectangle BoundingBox)> PerformOCVWithWordBoundingBoxes(string imagePath, List<string> expectedWords)
        {
            var results = new List<(string, Rectangle)>();

            using (var engine = new Tesseract.TesseractEngine(@"./testdata", "eng", Tesseract.EngineMode.Default))
            using (var img = Tesseract.Pix.LoadFromFile(imagePath))
            using (var page = engine.Process(img))
            {
                using (var iterator = page.GetIterator())
                {
                    iterator.Begin();
                    do
                    {
                        string word = iterator.GetText(Tesseract.PageIteratorLevel.Word);
                        if (!string.IsNullOrWhiteSpace(word))
                        {
                            string cleanedWord = Regex.Replace(word.Trim(), @"\s+", "");

                            foreach (var expWord in expectedWords)
                            {
                                string cleanedExpected = Regex.Replace(expWord.Trim(), @"\s+", "");

                                if (string.Equals(cleanedWord, cleanedExpected, StringComparison.OrdinalIgnoreCase))
                                {
                                    if (iterator.TryGetBoundingBox(Tesseract.PageIteratorLevel.Word, out var rect))
                                    {
                                        Rectangle boundingBox = new Rectangle(rect.X1, rect.Y1, rect.Width, rect.Height);
                                        results.Add((cleanedWord, boundingBox));
                                    }
                                }
                            }
                        }
                    } while (iterator.Next(Tesseract.PageIteratorLevel.Word));
                }
            }
            return results;
        }

        private void Ocr_Detection_Click(object sender, EventArgs e)
        {
            isOCRRequested = !isOCRRequested;

            if (isOCRRequested)
            {
                Ocr_Detection.Text = "Close OCR";
                Ocr_Detection.BackColor = Color.Red;
                UpdateSysMessage("OCR is ENABLED. Click Capture to run OCR.", Color.Orange);
            }
            else
            {
                Ocr_Detection.Text = "Open OCR";
                Ocr_Detection.BackColor = Color.Green;
                UpdateSysMessage("OCR is DISABLED.", Color.Gray);
                Txt_ExctOCR.Clear(); // Clear OCR text if needed
            }

        }

        private void Ocr_Detection_MouseEnter(object sender, EventArgs e)
        {
            if (Ocr_Detection.Text == "Start OCR")
            {
                Ocr_Detection.BackColor = Color.LightGreen;
            }
            else if (Ocr_Detection.Text == "Stop OCR")
            {
                Ocr_Detection.BackColor = Color.LightCoral;
            }

        }

        private void Ocr_Detection_MouseLeave(object sender, EventArgs e)
        {
            if (Ocr_Detection.Text == "Start OCR")
            {
                Ocr_Detection.BackColor = Color.Green;
            }
            else if (Ocr_Detection.Text == "Stop OCR")
            {
                Ocr_Detection.BackColor = Color.Red;
            }

        }


        private string PerformOCR()
        {
            try
            {
                string tempPath = "temp_ocr.png";

                // Save original image to temp file
                Original_image.Save(tempPath);

                // Load and preprocess image using OpenCvSharp
                Mat src = Cv2.ImRead(tempPath, ImreadModes.Grayscale);
                Cv2.Threshold(src, src, 0, 255, ThresholdTypes.Binary | ThresholdTypes.Otsu);

                // Overwrite with processed version
                Cv2.ImWrite(tempPath, src);

                // Initialize Tesseract
                string tessDataPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "testdata");
                using (var engine = new TesseractEngine(tessDataPath, "eng", EngineMode.Default))
                {
                    using (var img = Pix.LoadFromFile(tempPath))
                    {
                        using (var page = engine.Process(img))
                        {
                            return page.GetText();
                        }

                    }

                }

            }
            catch (Exception ex)
            {
                MessageBox.Show($"OCR failed: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return "OCR Failed: " + ex.Message;
            }

        }

        #endregion

        #region AI BASED OCR
        private void AI_OCR_Click(object sender, EventArgs e)
        {
            aiOcrEnabled = !aiOcrEnabled;

            if (aiOcrEnabled)
            {
                AI_OCR.Text = "Stop AI_OCR";
                AI_OCR.BackColor = Color.Red;
                AI_OCR.ForeColor = Color.White;

                TrainMode_btn.Visible = true;
                Extand_btn.Visible = true;
                clear_btn.Visible = true;
                checkROI_btn.Visible = true;
            }
            else
            {
                AI_OCR.Text = "AI_OCR";
                AI_OCR.ForeColor = Color.Black;
                AI_OCR.BackColor = SystemColors.Control;

                TrainMode_btn.Visible = false;
                Extand_btn.Visible = false;
                clear_btn.Visible = false;
                checkROI_btn.Visible = false;

                // 🔥 CLEAR ONLY HERE
                trainedRois.Clear();
                trainedTexts.Clear();
                previewText = "";

                Result_Image.Cursor = Cursors.Default;
                Result_Image.Invalidate();

                result_Display.Text = "";
                OK_Image.Visible = false;
                NG_Image.Visible = false;
            }
        }

        private void TrainMode_btn_Click(object sender, EventArgs e)
        {
            trainModeEnabled = !trainModeEnabled;
            if (trainModeEnabled)
            {
                isTrainingOCR = true;// 🔥 FORCE TRAIN MODE
                ProcessCapture();
                TrainMode_btn.BackColor = Color.LightGreen;
                Result_Image.Cursor = Cursors.Cross;
                previewText = "";
            }
            else
            {
                isTrainingOCR = false;


                TrainMode_btn.BackColor = SystemColors.Control;
                Result_Image.Cursor = Cursors.Default;
            }
        }

        private Bitmap PreprocessForOCR(Bitmap image)
        {
            Mat mat = BitmapConverter.ToMat(image);

            // Convert to gray
            Cv2.CvtColor(mat, mat, ColorConversionCodes.BGR2GRAY);

            // Increase contrast
            Cv2.EqualizeHist(mat, mat);

            // Blur slightly to remove noise
            Cv2.GaussianBlur(mat, mat, new OpenCvSharp.Size(3, 3), 0);

            // Adaptive threshold works better for industrial labels
            Cv2.AdaptiveThreshold(
                mat,
                mat,
                255,
                AdaptiveThresholdTypes.GaussianC,
                ThresholdTypes.Binary,
                31,
                5);

            return BitmapConverter.ToBitmap(mat);
        }


        private string RunOCR(Bitmap image, bool isTraining)
        {
            if (image == null) return "";

            Bitmap gray = PreprocessForOCR(image);


            Bitmap scaled = new Bitmap(
                gray,
                gray.Width * 2,
                gray.Height * 2);

            ocrEngine.SetVariable("user_defined_dpi", "300");
            ocrEngine.SetVariable(
                "tessedit_char_whitelist",
                "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789-./: ");

            // 🔥 SAME MODE FOR TRAIN + INSPECT
            ocrEngine.DefaultPageSegMode = PageSegMode.SingleBlock;

            using (var pix = PixConverter.ToPix(scaled))
            using (var page = ocrEngine.Process(pix))
            {
                return Normalize(page.GetText());
            }
        }

        private bool SimpleOCRSearch(Bitmap roi, string trainedText)
        {
            if (roi == null || string.IsNullOrEmpty(trainedText))
                return false;

            string detectedText = Normalize(RunOCR(roi, false));
            trainedText = Normalize(trainedText);

            UpdateSysMessage($"ROI Size: {roi.Width}x{roi.Height}", Color.Gray);

            UpdateSysMessage($"OCR RAW → {detectedText}", Color.LightBlue);

            return detectedText.StartsWith(trainedText) || detectedText.Contains(trainedText);
        }


        #endregion

        #region OCV
        private void Ocv_Detection_Click(object sender, EventArgs e)
        {
            isOCVRequested = !isOCVRequested;

            if (isOCVRequested)
            {
                Ocv_Detection.Text = "Stop OCV";
                Ocv_Detection.BackColor = Color.Red;
                tabControl2.SelectedTab = tabPage7;
                UpdateSysMessage("OCV ENABLED. Enter expected text and click Process.", Color.DarkOrange);

            }
            else
            {
                Ocv_Detection.Text = "Start OCV";
                Ocv_Detection.BackColor = Color.Green;
                tabControl2.SelectedTab = tabPage1; // Optional fallback
                UpdateSysMessage("OCV DISABLED.", Color.Red);
            }

        }

        private void Ocv_Detection_MouseEnter(object sender, EventArgs e)
        {
            if (Ocv_Detection.Text == "Start OCV")
            {
                Ocv_Detection.BackColor = Color.LightGreen;
            }
            else if (Ocv_Detection.Text == "Stop OCV")
            {
                Ocv_Detection.BackColor = Color.LightCoral;
            }

        }
        private void Ocv_Detection_MouseLeave(object sender, EventArgs e)
        {
            if (Ocv_Detection.Text == "Start OCV")
            {
                Ocv_Detection.BackColor = Color.Green;
            }
            else if (Ocv_Detection.Text == "Stop OCV")
            {
                Ocv_Detection.BackColor = Color.Red;
            }

        }

        private void btn_process_Click(object sender, EventArgs e)
        {
            tabControl2.SelectedTab = Tpg_Result;

            string expectedOCVText = Txt_ExctOCR.Text.Trim();

            if (!string.IsNullOrEmpty(expectedOCVText))
            {
                UpdateSysMessage($"Expected OCV Text Set: '{expectedOCVText}'", Color.Green);

                if (Original_image != null)
                {
                    // 👇 Preprocess the image to improve text detection
                    Bitmap preprocessed = PreprocessImageForOCV(Original_image);
                    string tempPath = "temp_ocr.png";
                    preprocessed.Save(tempPath);

                    // Split expected text into words
                    List<string> expectedWords = expectedOCVText
                        .Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)
                        .Select(w => w.Trim())
                        .ToList();

                    var matchedWords = PerformOCVWithWordBoundingBoxes(tempPath, expectedWords);

                    if (matchedWords.Count > 0)
                    {
                        Bitmap annotatedImage = new Bitmap(Original_image);

                        using (Graphics g = Graphics.FromImage(annotatedImage))
                        using (Pen greenPen = new Pen(Color.Lime, 2))
                        using (Font drawFont = new Font("Arial", 12, FontStyle.Bold))
                        using (SolidBrush drawBrush = new SolidBrush(Color.Lime))
                        {
                            foreach (var (word, boundingBox) in matchedWords)
                            {
                                g.DrawRectangle(greenPen, boundingBox);
                                g.DrawString(word, drawFont, drawBrush, new PointF(boundingBox.X, boundingBox.Y - 20));
                            }
                        }

                        Result_Image.Image = annotatedImage;
                        UpdateSysMessage($"OCV PASS: Found {matchedWords.Count} matching word(s).", Color.Green);
                        result_Display.Text = "OCV Passed";
                        result_Display.ForeColor = Color.Green;
                        resultTimer.Start();
                    }
                    else
                    {
                        Result_Image.Image = Original_image;
                        UpdateSysMessage($"OCV FAIL: None of the words '{expectedOCVText}' found.", Color.Red);
                        result_Display.Text = "OCV Failed";
                        result_Display.ForeColor = Color.Red;
                        resultTimer.Start();
                    }

                }
                else
                {
                    MessageBox.Show("No image captured yet!", "OCV Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }

            }
            else
            {
                UpdateSysMessage("Please enter a valid OCV text.", Color.Red);
            }

        }
        private Bitmap PreprocessImageForOCV(Image original)
        {
            Bitmap bmp = new Bitmap(original);

            Rectangle rect = new Rectangle(0, 0, bmp.Width, bmp.Height);
            BitmapData bmpData = bmp.LockBits(rect, ImageLockMode.ReadWrite, bmp.PixelFormat);

            int bytesPerPixel = Bitmap.GetPixelFormatSize(bmp.PixelFormat) / 8;
            int byteCount = bmpData.Stride * bmp.Height;
            byte[] pixels = new byte[byteCount];
            IntPtr ptrFirstPixel = bmpData.Scan0;

            System.Runtime.InteropServices.Marshal.Copy(ptrFirstPixel, pixels, 0, pixels.Length);

            int threshold = 150;

            for (int y = 0; y < bmp.Height; y++)
            {
                int row = y * bmpData.Stride;
                for (int x = 0; x < bmp.Width; x++)
                {
                    int i = row + x * bytesPerPixel;

                    // RGB to grayscale
                    byte b = pixels[i];
                    byte g = pixels[i + 1];
                    byte r = pixels[i + 2];

                    int gray = (int)(0.299 * r + 0.587 * g + 0.114 * b);
                    byte binary = (byte)(gray > threshold ? 255 : 0);

                    // Set new values
                    pixels[i] = binary;
                    pixels[i + 1] = binary;
                    pixels[i + 2] = binary;

                    if (bytesPerPixel == 4)
                        pixels[i + 3] = 255; // Alpha
                }

            }

            System.Runtime.InteropServices.Marshal.Copy(pixels, 0, ptrFirstPixel, pixels.Length);
            bmp.UnlockBits(bmpData);

            return bmp;
        }

        #endregion

        #region COORDINATES
        private void Btn_Coordinates_Click(object sender, EventArgs e)
        {
            isCoordinateDetectionEnabled = !isCoordinateDetectionEnabled;

            if (isCoordinateDetectionEnabled)
            {
                Btn_Coordinates.Text = "Stop Coordinates";
                Btn_Coordinates.BackColor = Color.Red;
                UpdateSysMessage("Coordinate detection ENABLED.", Color.DarkOrange);
            }
            else
            {
                Btn_Coordinates.Text = "Start Coordinates";
                Btn_Coordinates.BackColor = Color.Green;
                UpdateSysMessage("Coordinate detection DISABLED.", Color.Red);
            }

        }


        private void Btn_Coordinates_MouseEnter(object sender, EventArgs e)
        {
            if (Btn_Coordinates.Text == "Start Coordinates")
            {
                Btn_Coordinates.BackColor = Color.LightGreen;
            }
            else if (Btn_Coordinates.Text == "Stop Coordinates")
            {
                Btn_Coordinates.BackColor = Color.LightCoral;
            }
        }

        private void Btn_Coordinates_MouseLeave(object sender, EventArgs e)
        {
            if (Btn_Coordinates.Text == "Start Coordinates")
            {
                Btn_Coordinates.BackColor = Color.Green;
            }
            else if (Btn_Coordinates.Text == "Stop Coordinates")
            {
                Btn_Coordinates.BackColor = Color.Red;
            }
        }

        private void PerformCoordinateDetection(Bitmap bmp)
        {
            if (bmp == null)
            {
                UpdateSysMessage("No image for coordinate detection", Color.Red);
                return;
            }

            // Convert Bitmap to OpenCvSharp Mat
            Mat mat = OpenCvSharp.Extensions.BitmapConverter.ToMat(bmp);

            // Convert to grayscale
            Mat gray = new Mat();
            Cv2.CvtColor(mat, gray, ColorConversionCodes.BGR2GRAY);

            // Threshold to get binary image
            Mat thresh = new Mat();
            Cv2.Threshold(gray, thresh, 100, 255, ThresholdTypes.Binary);

            // Find contours
            OpenCvSharp.Point[][] contours;
            HierarchyIndex[] hierarchy;
            Cv2.FindContours(thresh, out contours, out hierarchy, RetrievalModes.External, ContourApproximationModes.ApproxSimple);

            if (contours.Length > 0)
            {
                var largest = contours.OrderByDescending(c => Cv2.ContourArea(c)).First();
                var rect = Cv2.BoundingRect(largest);

                int xCenter = rect.X + rect.Width / 2;
                int yCenter = rect.Y + rect.Height / 2;


                float originalWidth = 4016f;
                float originalHeight = 3036f;

                float physicalWidthMM = 600f;
                float physicalHeightMM = 400f;

                float scaleX = originalWidth / bmp.Width;
                float scaleY = originalHeight / bmp.Height;

                float xOriginal = xCenter * scaleX;
                float yOriginal = yCenter * scaleY;

                float mmPerPixelX = physicalWidthMM / originalWidth;
                float mmPerPixelY = physicalHeightMM / originalHeight;

                float x_mm = xOriginal * mmPerPixelX;
                float y_mm = yOriginal * mmPerPixelY;

                Cv2.Line(mat, new OpenCvSharp.Point(xCenter, 0), new OpenCvSharp.Point(xCenter, mat.Rows), Scalar.Yellow, 2); // Vertical
                Cv2.Line(mat, new OpenCvSharp.Point(0, yCenter), new OpenCvSharp.Point(mat.Cols, yCenter), Scalar.Yellow, 2); // Horizontal

                Cv2.Circle(mat, new OpenCvSharp.Point(xCenter, yCenter), 5, Scalar.Red, -1);

                Result_Image.Image = OpenCvSharp.Extensions.BitmapConverter.ToBitmap(mat);

                UpdateSysMessage($"Pixel Coordinates in current image: ({xCenter}, {yCenter})", Color.Green);
                UpdateSysMessage($"Mapped Pixel in full image: ({xOriginal:F1}, {yOriginal:F1})", Color.Teal);
                UpdateSysMessage($"Real-World Coordinates: X = {x_mm:F1} mm, Y = {y_mm:F1} mm", Color.DarkGreen);
            }
            else
            {
                UpdateSysMessage("No object detected for coordinate detection.", Color.Red);
            }

        }

        #endregion

        private void btnAutoMode_Click(object sender, EventArgs e)
        {
            templocatecheck = false;

            // Step 1: Object Detection
            if (chkPresence.Checked)
            {
                PerformTemplateMatching();  // This sets templocatecheck and objectRect

                if (!templocatecheck)
                {
                    UpdateSysMessage("Object not found.", Color.Red);
                    return;
                }

                UpdateSysMessage("Object detected.", Color.Green);
            }


            // Step 2: Coordinate Detection
            if (ChkCoordinates.Checked && templocatecheck)  // Capital C
            {
                if (Original_image != null && objectRect != Rectangle.Empty &&
                    objectRect.X >= 0 && objectRect.Y >= 0 &&
                    objectRect.Right <= Original_image.Width &&
                    objectRect.Bottom <= Original_image.Height)
                {
                    Bitmap cropped = ((Bitmap)Original_image).Clone(objectRect, Original_image.PixelFormat);
                    PerformCoordinateDetection(cropped);
                }
                else
                {
                    UpdateSysMessage("Invalid region or image for coordinate detection.", Color.Red);
                }
            }

            // Step 3: Optional Measurement
            if (chkMeasurement.Checked && templocatecheck)
            {
                int width = objectRect.Width;
                int height = objectRect.Height;
                UpdateSysMessage($"Measurement displayed. X: {width}, Y: {height}", Color.Blue);
            }

            if (templocatecheck)
            {
                Result_Image.Invalidate();
            }

            //Step 4 : Multi object detection
            if (chkMultiPresence.Checked)
            {

                MultipleTemplatematch();

            }

            if (chkMultiPresence.Checked && chkMeasurement.Checked)
            {
                List<OpenCvSharp.Point> centers = MultipleTemplatematch(); // Now returns center points

                if (centers.Count >= 2)
                {
                    // Measure distance between first two matched centers
                    OpenCvSharp.Point p1 = centers[0];
                    OpenCvSharp.Point p2 = centers[1];

                    double xDiff = p2.X - p1.X;
                    double yDiff = p2.Y - p1.Y;
                    double pixelDistance = Math.Sqrt(xDiff * xDiff + yDiff * yDiff);

                    // Convert pixel distance to mm using known resolution
                    double Xres = 0.2494;// calibrated value
                    double Yres = 0.2315;

                    double mmDistance = Math.Sqrt((xDiff * Xres) * (xDiff * Xres) + (yDiff * Yres) * (yDiff * Yres));
                    mmDistance = Math.Round(mmDistance, 3);

                    UpdateSysMessage($"Distance between objects: {mmDistance} mm", Color.DarkBlue);
                }
                else
                {
                    UpdateSysMessage("At least 2 matches required for measurement.", Color.Orange);
                }
            }


            if (chkPresence.Checked && chkMeasurement.Checked && templocatecheck)
            {
                if (startPoint != System.Drawing.Point.Empty && endPoint != System.Drawing.Point.Empty)
                {
                    int width = Math.Abs(endPoint.X - startPoint.X);
                    int height = Math.Abs(endPoint.Y - startPoint.Y);

                    double realWidth = width * pixelToMM;
                    double realHeight = height * pixelToMM;

                    UpdateSysMessage($"Rectangle width: {realWidth:F2} mm, height: {realHeight:F2} mm", Color.Green);

                    startPoint = System.Drawing.Point.Empty;
                    endPoint = System.Drawing.Point.Empty;
                    Result_Image.Invalidate();
                }
                else if (objectRect != Rectangle.Empty)
                {
                    Rectangle scaledRect = GetScaledRect(objectRect, Result_Image, Original_image);
                    double realWidth = scaledRect.Width * pixelToMM;
                    double realHeight = scaledRect.Height * pixelToMM;

                    // Calculate center

                    int centerX = scaledRect.X + scaledRect.Width / 2;
                    int centerY = scaledRect.Y + scaledRect.Height / 2;

                    // Draw '+' and coordinates on image
                    using (Graphics g = Graphics.FromImage(Result_Image.Image))
                    {
                        Pen greenPen = new Pen(Color.Green, 2);
                        Font drawFont = new Font("Arial", 12);
                        Brush drawBrush = Brushes.Yellow;

                        // Draw '+' symbol
                        g.DrawLine(greenPen, centerX - 5, centerY, centerX + 5, centerY); // Horizontal
                        g.DrawLine(greenPen, centerX, centerY - 5, centerX, centerY + 5); // Vertical

                        // Draw coordinates
                        g.DrawString($"({centerX}, {centerY})", drawFont, drawBrush, centerX + 10, centerY - 20);
                    }

                    Result_Image.Invalidate(); // Refresh picture box
                    UpdateSysMessage($"Template width: {realWidth:F2} mm, height: {realHeight:F2} mm", Color.Blue);
                }
                else
                {
                    UpdateSysMessage("No valid rectangle or object found for measurement.", Color.Red);
                }
            }

        }

        private Rectangle GetScaledRect(Rectangle imageRect, PictureBox pb, Bitmap img)
        {
            if (img == null || pb == null) return Rectangle.Empty;

            float imageAspect = (float)img.Width / img.Height;
            float boxAspect = (float)pb.Width / pb.Height;

            int drawWidth, drawHeight, offsetX = 0, offsetY = 0;

            if (imageAspect > boxAspect)
            {
                drawWidth = pb.Width;
                drawHeight = (int)(pb.Width / imageAspect);
                offsetY = (pb.Height - drawHeight) / 2;
            }
            else
            {
                drawHeight = pb.Height;
                drawWidth = (int)(pb.Height * imageAspect);
                offsetX = (pb.Width - drawWidth) / 2;

            }

            float scaleX = (float)drawWidth / img.Width;
            float scaleY = (float)drawHeight / img.Height;

            return new Rectangle(
                (int)(imageRect.X * scaleX) + offsetX,
                (int)(imageRect.Y * scaleY) + offsetY,
                (int)(imageRect.Width * scaleX),
                (int)(imageRect.Height * scaleY)

            );
        }


        private void open_dialog_Click(object sender, EventArgs e)
        {
            using (FolderBrowserDialog folderDialog = new FolderBrowserDialog())
            {
                DialogResult result = folderDialog.ShowDialog();
                if (result == DialogResult.OK && !string.IsNullOrWhiteSpace(folderDialog.SelectedPath))
                {

                    selectedFolderPath = folderDialog.SelectedPath;
                    textBox16.Text = selectedFolderPath;
                    MessageBox.Show("Folder selected: " + selectedFolderPath);

                }
            }
        }

        private void Auto_Trigger_Click(object sender, EventArgs e)
        {
            if (autoTriggerTimer.Enabled)
            {
                autoTriggerTimer.Stop();
                UpdateSysMessage("Auto mode stopped", Color.DarkRed);
                Auto_Trigger.Text = "Start Auto";
            }
            else
            {
                autoTriggerTimer.Start();
                UpdateSysMessage("Auto mode started", Color.DarkGreen);
                Auto_Trigger.Text = "Stop Auto";
            }
        }

        private void AutoTriggerTimer_Tick(object sender, EventArgs e)
        {
            if (Original_image != null)
            {
                TabPage tabToShow = Tpg_Result;

                Result_Image.Image = Original_image;
                UpdateSysMessage("Captured Image Displayed", Color.Green);

                if (isTemplateMatchingEnabled)
                {
                    if (Single_Image.Checked)
                    {
                        PerformTemplateMatching();
                    }
                    else if (Multiple_Image.Checked)
                    {
                        MultipleTemplatematch();
                    }
                }

                if (isCircleMeasurementEnabled)
                {
                    PerformCircleMeasurement(Original_image);
                    UpdateSysMessage("Circle Measurement completed.", Color.MediumPurple);
                }

                if (isCoordinateDetectionEnabled)
                {
                    PerformCoordinateDetection(Original_image);
                }

                if (isROIMatchingActive)
                {
                    PerformROIMatching();
                }

                if (isOCRRequested)
                {
                    string ocrText = PerformOCR();
                    Txt_ExctOCR.Text = ocrText;
                    UpdateSysMessage("OCR Completed", Color.DarkGreen);
                    tabToShow = tabPage7;
                }

                tabControl2.SelectedTab = tabToShow;
            }
            else
            {
                UpdateSysMessage("No image captured!", Color.Red);
            }

        }

        private void btnSaveSettings_Click(object sender, EventArgs e)
        {
            SaveSettingsToFile("PresenceTask1.json");
        }
        private void SaveSettingsToFile(string fileName)
        {
            string folderPath = @"D:\";

            Directory.CreateDirectory(folderPath);

            string filePath = Path.Combine(folderPath, fileName);

            var settings = new VisionSettings
            {
                Exposure = float.Parse(tbExposure.Text),
                Gain = float.Parse(tbGain.Text),
                FrameRate = float.Parse(tbFrameRate.Text),
                PixelFormat = cbPixelFormat.SelectedItem?.ToString() ?? "",

                IsTemplateMatching = isTemplateMatchingEnabled,
                IsMultipleTemplate = Multiple_Image.Checked,
                IsOCR = isOCRRequested,
                IsMeasurement = isMeasurementMode,
                IsCircleMeasurement = isCircleMeasurementEnabled
            };

            string json = JsonConvert.SerializeObject(settings, Formatting.Indented);
            File.WriteAllText(filePath, json);

            MessageBox.Show($"Settings saved successfully to {filePath}", "Success");
        }
        private void btnLoadSettings_Click(object sender, EventArgs e)
        {
            LoadSettingsFromFile();
        }

        private void LoadSettingsFromFile()
        {
            string folderPath = @"D:\";
            Directory.CreateDirectory(folderPath); // ensure it exists

            using (OpenFileDialog openFileDialog = new OpenFileDialog())
            {
                openFileDialog.InitialDirectory = folderPath;
                openFileDialog.Filter = "JSON Files (*.json)|*.json";
                openFileDialog.Title = "Select a saved settings file";

                if (openFileDialog.ShowDialog() == DialogResult.OK)
                {
                    string json = File.ReadAllText(openFileDialog.FileName);
                    var settings = JsonConvert.DeserializeObject<VisionSettings>(json);

                    tbExposure.Text = settings.Exposure.ToString("F1");
                    tbGain.Text = settings.Gain.ToString("F1");
                    tbFrameRate.Text = settings.FrameRate.ToString("F1");
                    cbPixelFormat.SelectedItem = settings.PixelFormat;

                    Single_Image.Checked = !settings.IsMultipleTemplate;
                    Multiple_Image.Checked = settings.IsMultipleTemplate;

                    if (settings.IsTemplateMatching != isTemplateMatchingEnabled)
                        TemplateMatching_btn.PerformClick();

                    if (settings.IsOCR != isOCRRequested)
                        Ocr_Detection.PerformClick();

                    if (settings.IsMeasurement != isMeasurementMode)
                        Measurement_btn.PerformClick();

                    Circle_measurement.Checked = settings.IsCircleMeasurement;

                    bnSetParam_Click(null, null);

                    MessageBox.Show("Settings loaded and applied successfully!", "Success");

                }

            }

        }

        private void Radius_Btn_Click(object sender, EventArgs e)
        {




        }

        private void tabPage4_Click(object sender, EventArgs e)
        {

        }

        private void button1_Click(object sender, EventArgs e)
        {

        }

        private void Clear_Click(object sender, EventArgs e)
        {
            // 🔹 Reset trained data
            trainedRois.Clear();
            trainedTexts.Clear();
            previewText = "";

            // 🔹 Reset OCR state
            ocrHitCount = 0;
            ocrPass = false;
            ocrInspectionDone = false;
            isTrainingOCR = false;
            trainModeEnabled = false;
            extendModeEnabled = false;

            // 🔹 Reset UI
            TrainMode_btn.BackColor = SystemColors.Control;
            Result_Image.Cursor = Cursors.Default;

            // 🔹 Clear result display
            result_Display.Text = "";
            OK_Image.Visible = false;
            NG_Image.Visible = false;

            // 🔹 Force repaint to remove ROI box
            Result_Image.Invalidate();

            UpdateSysMessage("AI OCR training cleared successfully.", Color.OrangeRed);
        }


        private void check_Btn_Click_1(object sender, EventArgs e)
        {
            ProcessCapture();
        }

        private void clear_btn_Click_1(object sender, EventArgs e)
        {
            // 🔹 Reset trained data
            trainedRois.Clear();
            trainedTexts.Clear();
            previewText = "";

            // 🔹 Reset OCR state
            ocrHitCount = 0;
            ocrPass = false;
            ocrInspectionDone = false;
            isTrainingOCR = false;
            trainModeEnabled = false;
            extendModeEnabled = false;

            // 🔹 Reset UI
            TrainMode_btn.BackColor = SystemColors.Control;
            Result_Image.Cursor = Cursors.Default;

            // 🔹 Clear result display
            result_Display.Text = "";
            OK_Image.Visible = false;
            NG_Image.Visible = false;

            // 🔹 Force repaint to remove ROI box
            Result_Image.Invalidate();

            UpdateSysMessage("AI OCR training cleared successfully.", Color.OrangeRed);
        }

        private void checkROI_btn_Click_1(object sender, EventArgs e)
        {
            if (trainedRois.Count == 0)
            {
                MessageBox.Show("Train first!");
                return;
            }
            ProcessCapture();

            extendModeEnabled = true;
            if (extendModeEnabled)
            {
                Extand_btn.BackColor = Color.LightGreen;
                Extand_btn.ForeColor = Color.White;
            }
            else
            {
                Extand_btn.BackColor = SystemColors.Control;
                Extand_btn.ForeColor = Color.Black;
            }
            Result_Image.Cursor = Cursors.Cross;
        }

        private void SysMessage_Textbox_TextChanged(object sender, EventArgs e)
        {

        }

        private void tabPage1_Click(object sender, EventArgs e)
        {

        }

        private void panel1_Paint_1(object sender, PaintEventArgs e)
        {

        }

        private void Result_Image_Click(object sender, EventArgs e)
        {

        }

        private void pictureBox1_Click(object sender, EventArgs e)
        {

        }

        private void tabPage2_Click(object sender, EventArgs e)
        {

        }

        private void tabPage6_Click(object sender, EventArgs e)
        {

        }

        private void dataGridView1_CellContentClick(object sender, DataGridViewCellEventArgs e)
        {

        }

        #region ROI Matching
        private void ROIMatching_Click(object sender, EventArgs e)
        {
            isROIMatchingActive = !isROIMatchingActive;

            if (isROIMatchingActive)
            {
                ROIMatching.Text = "ROI Close";
                ROIMatching.BackColor = Color.Red;
                UpdateSysMessage("ROI Matching Enabled", Color.Green);
            }
            else
            {

                ROIMatching.Text = "ROI Open";
                ROIMatching.BackColor = Color.Green;
                UpdateSysMessage("ROI Matching Disabled", Color.Red);

            }

        }

        private void ROIMatching_MouseEnter(object sender, EventArgs e)
        {

            if (ROIMatching.Text == "ROI Open")
            {
                ROIMatching.BackColor = Color.LightGreen;
            }
            else if (ROIMatching.Text == "ROI Close")
            {
                ROIMatching.BackColor = Color.LightCoral;
            }

        }

        private void ROIMatching_MouseLeave(object sender, EventArgs e)
        {

            if (ROIMatching.Text == "ROI Open")
            {
                ROIMatching.BackColor = Color.Green;
            }
            else if (ROIMatching.Text == "ROI Close")
            {
                ROIMatching.BackColor = Color.Red;
            }

        }

        private async void PerformROIMatching()
        {
            string exePath = System.IO.Path.GetDirectoryName(System.Reflection.Assembly.GetEntryAssembly().Location);
            sourceImage = BitmapConverter.ToMat(Original_image);
            H_maxValcntList.Clear();
            S_maxValcntList.Clear();
            Mat sourceGray = new Mat();
            double Hmaxval = 0, Smaxval = 0;
            double HmaxCntValue = 0.0, SmaxCntValue = 0.0;
            resultImage = sourceImage.Clone();
            Mat Hresult = new Mat();
            Mat Sresult = new Mat();
            Cv2.CvtColor(sourceImage, sourceGray, ColorConversionCodes.BGR2GRAY);

            List<Mat> HtemplateImages = Directory
                .EnumerateFiles(exePath + "\\Temp")
                .Where(path => Path.GetFileName(path).StartsWith("HRef", StringComparison.OrdinalIgnoreCase) &&
                    (path.EndsWith(".png") || path.EndsWith(".jpg") || path.EndsWith(".jpeg") ||
                     path.EndsWith(".bmp") || path.EndsWith(".tif") || path.EndsWith(".tiff")))
                .Select(path => new Mat(path, ImreadModes.Grayscale))
                .ToList();

            foreach (Mat templateImage in HtemplateImages)
            {
                Cv2.MatchTemplate(sourceGray, templateImage, Hresult, TemplateMatchModes.CCoeffNormed);
                Cv2.MinMaxLoc(Hresult, out _, out Hmaxval, out Hminloc, out Hmaxloc);
                _rec = new Rectangle(Hmaxloc.X, Hmaxloc.Y, templateImage.Width, templateImage.Height);
                H_maxValcntList.Add(Hmaxval);
                HmaxCntValue = H_maxValcntList.Any() ? H_maxValcntList.Max() : 0.0;

            }

            Bitmap bitmapImage = OpenCvSharp.Extensions.BitmapConverter.ToBitmap(sourceImage);
            using (Graphics g = Graphics.FromImage(bitmapImage))
            {

                Pen pen = HmaxCntValue > 0.90 ? new Pen(Color.Fuchsia, 12) : new Pen(Color.Red, 6);
                g.DrawRectangle(pen, _rec);

            }

            abs_rec = new Rectangle((Hmaxloc.X + 90), (Hmaxloc.Y - 230), 200, 210);
            Bitmap _ScrewCrop = CropImg(bitmapImage, abs_rec);
            Mat ScrewMat = BitmapConverter.ToMat(_ScrewCrop);

            Mat screwGray = new Mat();
            Cv2.CvtColor(ScrewMat, screwGray, ColorConversionCodes.BGR2GRAY);

            List<Mat> StemplateImages = Directory
                .EnumerateFiles(exePath + "\\Temp")
                .Where(path => Path.GetFileName(path).StartsWith("SRef", StringComparison.OrdinalIgnoreCase) &&
                    (path.EndsWith(".png") || path.EndsWith(".jpg") || path.EndsWith(".jpeg") ||
                     path.EndsWith(".bmp") || path.EndsWith(".tif") || path.EndsWith(".tiff")))
                .Select(path => new Mat(path, ImreadModes.Grayscale))
                .ToList();

            foreach (Mat StemplateImage in StemplateImages)
            {

                Cv2.MatchTemplate(screwGray, StemplateImage, Sresult, TemplateMatchModes.CCoeffNormed);
                Cv2.MinMaxLoc(Sresult, out _, out Smaxval, out Sminloc, out Smaxloc);
                S_maxValcntList.Add(Smaxval);
                SmaxCntValue = S_maxValcntList.Any() ? S_maxValcntList.Max() : 0.0;

            }

            using (Graphics g = Graphics.FromImage(bitmapImage))
            {

                Pen pen = SmaxCntValue > 0.75 ? new Pen(Color.Green, 12) : new Pen(Color.Red, 6);
                g.DrawRectangle(pen, abs_rec);

            }

            if (SmaxCntValue > 0.75)
            {

                UpdateSysMessage("Template matched. Screw Matching Percentage: " + SmaxCntValue.ToString("F2"), Color.Green);
                result_Display.Text = "Pass";
                result_Display.ForeColor = Color.Green;
                OK_Image.Visible = true;
                NG_Image.Visible = false;
                resultTimer.Start();

            }
            else
            {
                UpdateSysMessage("Template not matched. Screw Matching Percentage: " + SmaxCntValue.ToString("F2"), Color.Red);
                result_Display.Text = "Fail";
                result_Display.ForeColor = Color.Red;
                OK_Image.Visible = false;
                NG_Image.Visible = true;
                resultTimer.Start();
            }
            Result_Image.Image = bitmapImage;
        }

        #endregion
        private Bitmap CropImg(Bitmap b, Rectangle r)
        {
            var nb = new Bitmap(r.Width, r.Height);
            using (Graphics g = Graphics.FromImage(nb))
            {
                g.DrawImage(b, 0, 0, r, GraphicsUnit.Pixel);
                return nb;
            }

        }

        private void button8_Click(object sender, EventArgs e)
        {
            ipSet_panel.Visible = true;
            ipSet_panel.BringToFront();
        }
        private void UpdateSysMessage(string message, Color color)
        {
            string date = DateTime.Now.ToString("yyyy-MM-dd");
            string time = DateTime.Now.ToString("HH:mm:ss");
            string formattedMessage = $"{date} {time} : {message}";

            if (SysMessage_Textbox.InvokeRequired)
            {

                SysMessage_Textbox.Invoke((MethodInvoker)(() =>
                {

                    AppendToSysMessageTextbox(formattedMessage, color);

                }));

            }
            else
            {
                AppendToSysMessageTextbox(formattedMessage, color);
            }

            string[] resultKeywords = { "Matched", "Not Matched", "OCR", "diameter", "result", "distance", "angle", "area", "width", "height" };

            bool isInspectionResult = resultKeywords.Any(keyword =>
                message.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0);

            if (isInspectionResult)
            {

                string result = "";
                if (message.IndexOf("Not Matched", StringComparison.OrdinalIgnoreCase) >= 0)
                    result = "FAIL";
                else if (message.IndexOf("Matched", StringComparison.OrdinalIgnoreCase) >= 0)
                    result = "PASS";
                else if (message.IndexOf("OCR", StringComparison.OrdinalIgnoreCase) >= 0)
                    result = "OCR";

                if (dataGridView1.InvokeRequired)
                {

                    dataGridView1.Invoke((MethodInvoker)(() =>
                    {
                        dataGridView1.Rows.Add(logRowCounter++, date, time, message, result, "");
                        dataGridView1.FirstDisplayedScrollingRowIndex = dataGridView1.RowCount - 1;
                    }));

                }
                else
                {

                    dataGridView1.Rows.Add(logRowCounter++, date, time, message, result, "");
                    dataGridView1.FirstDisplayedScrollingRowIndex = dataGridView1.RowCount - 1;

                }

            }

        }
        private void AppendToSysMessageTextbox(string formattedMessage, Color color)
        {
            int currentTextLength = SysMessage_Textbox.TextLength;
            SysMessage_Textbox.AppendText(formattedMessage + Environment.NewLine);
            SysMessage_Textbox.Select(currentTextLength, formattedMessage.Length);
            SysMessage_Textbox.SelectionColor = color;
            SysMessage_Textbox.Select(SysMessage_Textbox.TextLength, 0);
            SysMessage_Textbox.SelectionColor = SysMessage_Textbox.ForeColor;
            SysMessage_Textbox.ScrollToCaret(); ;

        }

    }

}