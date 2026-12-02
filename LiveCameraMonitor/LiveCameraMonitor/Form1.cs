using Microsoft.Data.SqlClient;
using System.Data;
using System.Diagnostics;
using static System.Windows.Forms.VisualStyles.VisualStyleElement;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Threading.Tasks; 

namespace LiveCameraMonitor
{
    public partial class Form1 : Form
    {
        private Process ffmpegProcess;

        private CancellationTokenSource cameraTokenSource;

        private string outputPath = "";

        // Ai path 
        private string aiOutputPath = "";

        //Playback variable added
        private Process playbackProcess;
        private bool isPlayback = false;
        private string playbackOutputPath = "";

        public Form1()
        {
            InitializeComponent();

            dateTimePicker1.Format = DateTimePickerFormat.Custom;
            dateTimePicker1.CustomFormat = "dd-MM-yyyy HH:mm:ss";
            dateTimePicker1.ShowUpDown = true;

        }

        private void pictureBox2_Click(object sender, EventArgs e)
        {

        }

        private void pictureBox4_Click(object sender, EventArgs e)
        {

        }

        private void GetData()
        {
            string conStr = "Server=(localdb)\\MSSQLLocalDB;Database=Livecamera;Integrated Security=True;TrustServerCertificate=True;";

            using (SqlConnection con = new SqlConnection(conStr))
            {
                string query = "SELECT * FROM DVRDetailss";

                SqlDataAdapter da = new SqlDataAdapter(query, con);

                DataTable dt = new DataTable();

                da.Fill(dt);

                comboBox1.DataSource = dt;
                comboBox1.DisplayMember = "SiteName";
                //comboBox1.ValueMember = "Sr";
            }
        }

        private void Form1_Load(object sender, EventArgs e)
        {
            //f TIME.Stop(); // default stop.
            GetData();
        }

        private void comboBox2_SelectedIndexChanged(object sender, EventArgs e)
        {

        }

        private void comboBox1_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (comboBox1.SelectedItem is DataRowView row)
            {
                comboBox2.Items.Clear();

                string channels = row["Channel"].ToString();

                string[] channelList = channels.Split(',');



                foreach (string ch in channelList)
                {
                    string channelNo = ch.Trim();

                    if (channelNo != "")
                    {
                        comboBox2.Items.Add("Cam " + channelNo);
                    }
                }

                if (comboBox2.Items.Count > 0)
                    comboBox2.SelectedIndex = 0;
            }
        }

        private async void button1_Click(object sender, EventArgs e)
        {
            if (isStart == 1)
            {
                MessageBox.Show("Camera is already running!");
                return;
            }

            await StartLive();
        }

        private void DisplayCameraImage()
        {
            if (string.IsNullOrEmpty(outputPath))
                return;

            if (!File.Exists(outputPath))
                return;

            try
            {
                using (FileStream fs = new FileStream(
                    outputPath,
                    FileMode.Open,
                    FileAccess.Read,
                    FileShare.ReadWrite))
                using (Image tempImage = Image.FromStream(fs))
                {
                    Image newImage = new Bitmap(tempImage);

                    Image oldImage = pictureBox4.Image;

                    pictureBox4.Image = newImage;

                    oldImage?.Dispose();
                }
            }
            catch (IOException)
            {
                // FFmpeg is writing the image; retry next loop
            }
            catch (ArgumentException)
            {
                // Incomplete image; retry next loop
            }
        }


        // ai detaction 


        private Process aiProcess;

        private void StartAIProcess(string rtspURL, string aiOutputPath)
        {
            string pythonPath =
                @"C:\AI_Project\venv\Scripts\python.exe";

            string scriptPath =
                Path.Combine(Application.StartupPath,
                             "AI", "live_detect.py");

            ProcessStartInfo psi = new ProcessStartInfo();

            psi.FileName = pythonPath;

            psi.Arguments =
                "\"" + scriptPath + "\" \"" +
                rtspURL + "\" \"" +
                aiOutputPath + "\"";

            psi.UseShellExecute = false;
            psi.CreateNoWindow = true;

            psi.RedirectStandardOutput = true;
            psi.RedirectStandardError = true;

            aiProcess = new Process();
            aiProcess.StartInfo = psi;

            aiProcess.Start();
        }









        int isStart = 0;
        // Process ffmpegProcess;
        //string outputPath = "";

        private async Task StartLive()
        {
            if (!(comboBox1.SelectedItem is DataRowView row) ||
                comboBox2.SelectedItem == null)
            {
                MessageBox.Show("Please select Site and Channel!");
                return;
            }

            // Stop previous camera and its while loop
            StopCurrentCamera();

            // Create a new cancellation token for this camera
            cameraTokenSource = new CancellationTokenSource();

            CancellationToken token = cameraTokenSource.Token;

            string dvrIP = row["DVRIP"].ToString();
            string username = row["DVRUser"].ToString();
            string password = row["Pass"].ToString();

            string channel = comboBox2.Text.Replace("Cam ", "");

            string rtspURL = "rtsp://" + username + ":" + password + "@" +
                             dvrIP + ":554/cam/realmonitor?channel=" +
                             channel + "&subtype=0";

            string folderPath = Path.Combine(
                Application.StartupPath, "capimages");

            Directory.CreateDirectory(folderPath);

            outputPath = Path.Combine(folderPath, "LiveCamera.jpg");

            string ffmpegPath = @"C:\ffmpeg\bin\ffmpeg.exe";

            if (!File.Exists(ffmpegPath))
            {
                MessageBox.Show("FFmpeg not found!");
                return;
            }

            ProcessStartInfo psi = new ProcessStartInfo();

            psi.FileName = ffmpegPath;

            psi.Arguments = "-rtsp_transport tcp -i \"" + rtspURL +
                            "\" -an -vf fps=2 -q:v 2 -update 1 -y \"" +
                            outputPath + "\"";

            psi.UseShellExecute = false;
            psi.CreateNoWindow = true;

            ffmpegProcess = new Process();
            ffmpegProcess.StartInfo = psi;
            ffmpegProcess.Start();

            // Keep refreshing image until this camera is cancelled
            while (!token.IsCancellationRequested)
            {
                DisplayCameraImage();

                await Task.Delay(500, token)
                          .ContinueWith(task => { });
            }
        }


        private void StopCurrentCamera()
        {
            // Stop the previous while loop
            if (cameraTokenSource != null)
            {
                cameraTokenSource.Cancel();
                cameraTokenSource.Dispose();
                cameraTokenSource = null;
            }

            // Stop previous FFmpeg process
            if (ffmpegProcess != null)
            {
                if (!ffmpegProcess.HasExited)
                {
                    ffmpegProcess.Kill();
                    ffmpegProcess.WaitForExit();
                }

                ffmpegProcess.Dispose();
                ffmpegProcess = null;
            }

            // Clear PictureBox
            Image oldImage = pictureBox4.Image;
            pictureBox4.Image = null;
            oldImage?.Dispose();

            // Delete previous snapshot
            if (!string.IsNullOrEmpty(outputPath) &&
                File.Exists(outputPath))
            {
                File.Delete(outputPath);
            }
        }



        private void button2_Click(object sender, EventArgs e)
        {
            StopCurrentCamera();
            //StopPlayback();

            MessageBox.Show("Camera stopped successfully!");
        }

        //palyback method creation 

        //private void StartPlayback()
        //{
        //    if (!(comboBox1.SelectedItem is DataRowView row) ||
        //        comboBox2.SelectedItem == null)
        //    {
        //        MessageBox.Show("Please select Site and Channel!");
        //        return;
        //    }

        //    // Stop previous playback
        //    StopPlayback();

        //    string dvrIP = row["DVRIP"].ToString();
        //    string port = row["Port"].ToString();
        //    string username = row["DVRUser"].ToString();
        //    string password = row["Pass"].ToString();

        //    string channel = comboBox2.Text.Replace("Cam ", "");

        //    // Start Date and Time
        //    DateTime startDateTime = dateTimePicker1.Value;

        //    // Add 5 minutes
        //    DateTime endDateTime = startDateTime.AddMinutes(5);

        //    string startTime = startDateTime.ToString("yyyy_MM_dd_HH_mm_ss");
        //    string endTime = endDateTime.ToString("yyyy_MM_dd_HH_mm_ss");

        //    // Playback RTSP URL (example format)
        //    string playbackURL =
        //        "rtsp://" + username + ":" + password + "@" +
        //        dvrIP + ":" + port +
        //        "/cam/playback?channel=" + channel +
        //        "&starttime=" + startTime +
        //        "&endtime=" + endTime;

        //    // Create folder
        //    string folderPath = Path.Combine(
        //        Application.StartupPath, "PlaybackImages");

        //    Directory.CreateDirectory(folderPath);

        //    playbackOutputPath = Path.Combine(
        //        folderPath, "Playback.jpg");

        //    string ffmpegPath = @"C:\ffmpeg\bin\ffmpeg.exe";

        //    if (!File.Exists(ffmpegPath))
        //    {
        //        MessageBox.Show("FFmpeg not found!");
        //        return;
        //    }

        //    // Start FFmpeg
        //    ProcessStartInfo psi = new ProcessStartInfo();

        //    psi.FileName = ffmpegPath;

        //    psi.Arguments =
        //        "-rtsp_transport tcp -i \"" + playbackURL +
        //        "\" -an -vf fps=2 -q:v 2 -update 1 -y \"" +
        //        playbackOutputPath + "\"";

        //    psi.UseShellExecute = false;
        //    psi.CreateNoWindow = true;

        //    playbackProcess = new Process();
        //    playbackProcess.StartInfo = psi;
        //    playbackProcess.Start();

        //    isPlayback = true;

        //    // Refresh playback image
        //    while (isPlayback)
        //    {
        //        DisplayPlaybackImage();

        //        Application.DoEvents();

        //        System.Threading.Thread.Sleep(500);

        //        if (playbackProcess.HasExited)
        //        {
        //            isPlayback = false;
        //        }
        //    }
        //}
        private void StartPlayback1()
        {
            if (!(comboBox1.SelectedItem is DataRowView row) ||
                comboBox2.SelectedItem == null)
            {
                MessageBox.Show("Please select Site and Channel!");
                return;
            }

            // Stop previous playback
            StopPlayback();

            string dvrIP = row["DVRIP"].ToString();
            string port = row["DVRPort"].ToString();
            string username = row["DVRUser"].ToString();
            string password = row["Pass"].ToString();

            string channel = comboBox2.Text.Replace("Cam ", "");

            // Start Date and Time
            DateTime startDateTime = dateTimePicker1.Value;

            // Add 5 minutes
            DateTime endDateTime = startDateTime.AddMinutes(5);

            string startTime = startDateTime.ToString("yyyy_MM_dd_HH_mm_ss");
            string endTime = endDateTime.ToString("yyyy_MM_dd_HH_mm_ss");

            // Playback RTSP URL (example format)
            string playbackURL =
                "rtsp://" + username + ":" + password + "@" +
                dvrIP + ":" + port +
                "/cam/playback?channel=" + channel +
                "&starttime=" + startTime +
                "&endtime=" + endTime;

            // Create folder
            string folderPath = Path.Combine(
                Application.StartupPath, "PlaybackImages");

            Directory.CreateDirectory(folderPath);

            playbackOutputPath = Path.Combine(
                folderPath, "Playback.jpg");

            string ffmpegPath = @"C:\ffmpeg\bin\ffmpeg.exe";

            if (!File.Exists(ffmpegPath))
            {
                MessageBox.Show("FFmpeg not found!");
                return;
            }

            // Start FFmpeg
            ProcessStartInfo psi = new ProcessStartInfo();

            psi.FileName = ffmpegPath;

            psi.Arguments =
                "-rtsp_transport tcp -i \"" + playbackURL +
                "\" -an -vf fps=2 -q:v 2 -update 1 -y \"" +
                playbackOutputPath + "\"";

            psi.UseShellExecute = false;
            psi.CreateNoWindow = true;

            playbackProcess = new Process();
            playbackProcess.StartInfo = psi;
            playbackProcess.Start();

            isPlayback = true;

            // Refresh playback image
            while (isPlayback)
            {
                DisplayPlaybackImage();

                Application.DoEvents();

                System.Threading.Thread.Sleep(500);

                if (playbackProcess.HasExited)
                {
                    isPlayback = false;
                }
            }
        }
        private void StopPlayback()
        {
            isPlayback = false;

            if (playbackProcess != null)
            {
                if (!playbackProcess.HasExited)
                {
                    playbackProcess.Kill();
                    playbackProcess.WaitForExit();
                }

                playbackProcess.Dispose();
                playbackProcess = null;
            }

            Image oldImage = pictureBox4.Image;
            pictureBox4.Image = null;
            oldImage?.Dispose();

            if (File.Exists(playbackOutputPath))
            {
                File.Delete(playbackOutputPath);
            }
        }

        private void DisplayPlaybackImage()
        {
            if (!File.Exists(playbackOutputPath))
                return;

            try
            {
                using (FileStream fs = new FileStream(
                    playbackOutputPath,
                    FileMode.Open,
                    FileAccess.Read,
                    FileShare.ReadWrite))
                {
                    using (Image tempImage = Image.FromStream(fs))
                    {
                        Image newImage = new Bitmap(tempImage);

                        Image oldImage = pictureBox4.Image;
                        pictureBox4.Image = newImage;

                        oldImage?.Dispose();
                    }
                }
            }
            catch (IOException)
            {
            }
            catch (ArgumentException)
            {
            }
        }

        // display play back

        //private void DisplayPlaybackImage()
        //{
        //    if (!File.Exists(playbackOutputPath))
        //        return;

        //    try
        //    {
        //        using (FileStream fs = new FileStream(
        //            playbackOutputPath,
        //            FileMode.Open,
        //            FileAccess.Read,
        //            FileShare.ReadWrite))
        //        {
        //            using (Image tempImage = Image.FromStream(fs))
        //            {
        //                Image newImage = new Bitmap(tempImage);

        //                Image oldImage = pictureBox4.Image;
        //                pictureBox4.Image = newImage;

        //                oldImage?.Dispose();
        //            }
        //        }
        //    }
        //    catch (IOException)
        //    {
        //    }
        //    catch (ArgumentException)
        //    {
        //    }
        //}

        ////stop play back 
        //private void StopPlayback()
        //{
        //    if (playbackTokenSource != null)
        //    {
        //        playbackTokenSource.Cancel();
        //        playbackTokenSource = null;
        //    }

        //    if (playbackProcess != null)
        //    {
        //        if (!playbackProcess.HasExited)
        //        {
        //            playbackProcess.Kill();
        //            playbackProcess.WaitForExit();
        //        }

        //        playbackProcess.Dispose();
        //        playbackProcess = null;
        //    }

        //    Image oldImage = pictureBox4.Image;
        //    pictureBox4.Image = null;
        //    oldImage?.Dispose();

        //    if (!string.IsNullOrEmpty(playbackOutputPath) &&
        //        File.Exists(playbackOutputPath))
        //    {
        //        File.Delete(playbackOutputPath);
        //    }
        //}

        //playback event 
        private  async void playbackbutton3_Click(object sender, EventArgs e)
        {
            // await StartPlayback();
            StartPlayback1();
        }
    }
}
