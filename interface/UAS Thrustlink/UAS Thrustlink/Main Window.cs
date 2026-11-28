using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.IO.Ports;
using System.IO;
using System.Globalization;
using System.Windows.Forms.DataVisualization.Charting;

namespace UAS_Thrustlink
{
    public partial class Thrustlink : Form
    {
        private sealed class TelemetrySample
        {
            public DateTime Time;
            public double Pulse, Voltage, Current, F1, F2, F3;
            public double Thrust { get { return F1 + F2 + F3; } }
            public double Power { get { return Voltage * Current; } }
            public double Efficiency { get { return Power > 0 ? Thrust / Power : 0; } }
        }

        private const int MinLayoutWidth = 800;
        private const int MinLayoutHeight = 840;
        private Panel scrollCanvas;
        private readonly List<TelemetrySample> graphSamples = new List<TelemetrySample>();
        private DateTime? graphStartTime;
        private bool graphPaused;
        private TabControl graphTabs;
        private readonly List<Chart> timeCharts = new List<Chart>();
        private Chart thrustTimeChart;
        private Chart throttleTimeChart;
        private Chart powerTimeChart;
        private Chart voltageTimeChart;
        private Chart currentTimeChart;
        private Chart efficiencyTimeChart;
        private Chart cellsTimeChart;
        private Button pauseGraphButton;
        private Button clearGraphButton;
        private Label graphStatusLabel;

        public Thrustlink()
        {
            InitializeComponent();
            InitializeGraphTabs();
        }

        private void InitializeGraphTabs()
        {
            AutoScroll = true;
            AutoScrollMinSize = new Size(MinLayoutWidth, MinLayoutHeight);
            MinimumSize = new Size(480, 360);
            scrollCanvas = new Panel { Location = new Point(0, 0) };

            var existingControls = new Control[]
            {
                serialConnectionGroupBox, dashboardGroupBox, serialTextBox,
                richTextBox1, clearButton, saveButton, infoButton
            };
            foreach (Control control in existingControls)
            {
                Controls.Remove(control);
                control.Anchor = AnchorStyles.Top | AnchorStyles.Left;
                scrollCanvas.Controls.Add(control);
            }

            dashboardGroupBox.Text = "PWM Signal";

            graphStatusLabel = new Label { AutoSize = true, Text = "Waiting for telemetry" };
            pauseGraphButton = new Button { Size = new Size(110, 32), Text = "Pause" };
            pauseGraphButton.Click += (sender, e) =>
            {
                graphPaused = !graphPaused;
                pauseGraphButton.Text = graphPaused ? "Resume" : "Pause";
                if (!graphPaused) RebuildLiveChart();
            };
            clearGraphButton = new Button { Size = new Size(110, 32), Text = "Clear graphs" };
            clearGraphButton.Click += (sender, e) => ClearGraphs();

            graphTabs = new TabControl();
            thrustTimeChart = CreateTimeChart("Thrust vs time", "Thrust (g)", "Raw", "Median");
            throttleTimeChart = CreateTimeChart("Throttle vs time", "Throttle (µs)", "Throttle");
            powerTimeChart = CreateTimeChart("Electrical power vs time", "Power (W)", "Raw", "Median");
            voltageTimeChart = CreateTimeChart("Voltage vs time", "Voltage (V)", "Voltage");
            currentTimeChart = CreateTimeChart("Current vs time", "Current (A)", "Raw", "Median");
            efficiencyTimeChart = CreateTimeChart("Efficiency vs time", "Efficiency (g/W)", "Raw", "Median");
            cellsTimeChart = CreateTimeChart("Load cells vs time", "Calibrated load-cell reading", "F1", "F2", "F3");
            AddTimeGraphTab("Thrust", thrustTimeChart);
            AddTimeGraphTab("Throttle", throttleTimeChart);
            AddTimeGraphTab("Power", powerTimeChart);
            AddTimeGraphTab("Voltage", voltageTimeChart);
            AddTimeGraphTab("Current", currentTimeChart);
            AddTimeGraphTab("Efficiency", efficiencyTimeChart);
            AddTimeGraphTab("Cells", cellsTimeChart);

            scrollCanvas.Controls.Add(graphTabs);
            scrollCanvas.Controls.Add(graphStatusLabel);
            scrollCanvas.Controls.Add(pauseGraphButton);
            scrollCanvas.Controls.Add(clearGraphButton);
            Controls.Add(scrollCanvas);

            foreach (TabPage page in graphTabs.TabPages)
                page.Resize += (sender, e) => LayoutGraphCharts();
            graphTabs.SelectedIndexChanged += (sender, e) => LayoutGraphCharts();
            Resize += (sender, e) => LayoutMainContent();
            Shown += (sender, e) =>
            {
                Rectangle workArea = Screen.FromControl(this).WorkingArea;
                if (Width > workArea.Width || Height > workArea.Height)
                    WindowState = FormWindowState.Maximized;
                LayoutMainContent();
            };
            LayoutMainContent();
        }

        private void AddTimeGraphTab(string tabName, Chart chart)
        {
            var page = new TabPage(tabName);
            chart.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            page.Controls.Add(chart);
            graphTabs.TabPages.Add(page);
            timeCharts.Add(chart);
        }

        private Chart CreateTimeChart(string title, string yAxisTitle, params string[] seriesNames)
        {
            var chart = new Chart { BackColor = Color.White, Palette = ChartColorPalette.None };
            var area = new ChartArea("Plot");
            area.AxisX.Title = "Time (s)";
            area.AxisY.Title = yAxisTitle;
            area.AxisX.MajorGrid.LineColor = Color.Gainsboro;
            area.AxisY.MajorGrid.LineColor = Color.Gainsboro;
            area.AxisX.LabelStyle.Format = "0";
            area.AxisX.TitleFont = new Font("Segoe UI", 8);
            area.AxisY.TitleFont = new Font("Segoe UI", 8);
            chart.ChartAreas.Add(area);
            chart.Titles.Add(title);

            foreach (string name in seriesNames)
            {
                Color color = name == "Raw" ? Color.FromArgb(100, 128, 128, 128) :
                    name == "Median" ? Color.RoyalBlue :
                    name == "Throttle" ? Color.DarkOrange :
                    name == "Voltage" ? Color.DarkViolet :
                    name == "F1" ? Color.RoyalBlue :
                    name == "F2" ? Color.DarkOrange :
                    name == "F3" ? Color.ForestGreen : Color.Firebrick;
                AddLineSeries(chart, name, area.Name, color, name == "Raw" ? 1 : 3);
            }
            return chart;
        }

        private void LayoutMainContent()
        {
            if (graphTabs == null || scrollCanvas == null) return;
            int layoutWidth = Math.Max(MinLayoutWidth, ClientSize.Width);
            int layoutHeight = Math.Max(MinLayoutHeight, ClientSize.Height);
            scrollCanvas.Size = new Size(layoutWidth, layoutHeight);

            int contentWidth = layoutWidth - 48;
            serialConnectionGroupBox.SetBounds(24, 23, Math.Min(670, contentWidth), 108);
            dashboardGroupBox.SetBounds(24, 142, contentWidth, 130);
            signalLabel.SetBounds(24, 33, 180, 32);
            pulseNumericBox.SetBounds(210, 30, 110, 34);
            pulseTrackBar.SetBounds(12, 66, contentWidth - 24, 55);

            int graphTop = 310;
            int graphHeight = Math.Max(260, Math.Min(430, layoutHeight - graphTop - 330));
            graphTabs.SetBounds(24, graphTop, contentWidth, graphHeight);
            graphStatusLabel.Location = new Point(24, graphTop - 29);
            int actionRight = 24 + contentWidth - 16;
            clearGraphButton.SetBounds(actionRight - clearGraphButton.Width, graphTop - 36, clearGraphButton.Width, 32);
            pauseGraphButton.SetBounds(clearGraphButton.Left - 8 - pauseGraphButton.Width, graphTop - 36, pauseGraphButton.Width, 32);

            int serialTop = graphTabs.Bottom + 35;
            serialTextBox.SetBounds(24, serialTop, contentWidth, 31);
            int logTop = serialTextBox.Bottom + 18;
            int buttonX = layoutWidth - 174;
            richTextBox1.SetBounds(24, logTop, layoutWidth - 212, Math.Max(140, layoutHeight - logTop - 25));
            clearButton.SetBounds(buttonX, logTop, 150, 44);
            saveButton.SetBounds(buttonX, logTop + 56, 150, 44);
            infoButton.SetBounds(buttonX, Math.Max(logTop + 112, layoutHeight - 69), 150, 44);
            LayoutGraphCharts();
        }

        private void LayoutGraphCharts()
        {
            if (graphTabs == null) return;
            foreach (Chart chart in timeCharts)
            {
                int pageWidth = chart.Parent.ClientSize.Width;
                int chartWidth = Math.Max(100, Math.Min(1300, pageWidth - 24));
                int chartLeft = Math.Max(4, (pageWidth - chartWidth) / 2);
                chart.SetBounds(chartLeft, 4, chartWidth, Math.Max(100, chart.Parent.ClientSize.Height - 12));
            }
        }

        private static void AddLineSeries(Chart chart, string name, string area, Color color, int width)
        {
            chart.Series.Add(new Series(name)
            {
                ChartArea = area,
                ChartType = SeriesChartType.Line,
                BorderWidth = width,
                Color = color,
                XValueType = ChartValueType.Double,
                YValueType = ChartValueType.Double
            });
        }

        private void AddTelemetryToGraphs(string line, DateTime receivedAt)
        {
            var values = new Dictionary<string, double>();
            string[] parts = line.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i + 1 < parts.Length; i++)
            {
                string key = parts[i].TrimEnd(':');
                double value;
                if (double.TryParse(parts[i + 1], NumberStyles.Float, CultureInfo.InvariantCulture, out value))
                {
                    values[key] = value;
                    i++;
                }
            }

            double pulse, voltage, current, f1, f2, f3;
            if (!values.TryGetValue("Throttle", out pulse) || !values.TryGetValue("V", out voltage) ||
                !values.TryGetValue("C", out current) || !values.TryGetValue("F1", out f1) ||
                !values.TryGetValue("F2", out f2) || !values.TryGetValue("F3", out f3)) return;

            if (!graphStartTime.HasValue) graphStartTime = receivedAt;
            var sample = new TelemetrySample { Time = receivedAt, Pulse = pulse, Voltage = voltage, Current = current, F1 = f1, F2 = f2, F3 = f3 };
            graphSamples.Add(sample);
            graphSamples.RemoveAll(s => (receivedAt - s.Time).TotalSeconds > 60);
            double gapMs = graphSamples.Count > 1 ? (graphSamples[graphSamples.Count - 1].Time - graphSamples[graphSamples.Count - 2].Time).TotalMilliseconds : 0;
            graphStatusLabel.Text = String.Format(CultureInfo.InvariantCulture,
                "Thrust: {0:0.000} g   PWM: {1:0} µs   Power: {2:0.0} W   Gap: {3:0} ms",
                sample.Thrust, sample.Pulse, sample.Power, gapMs);
            if (!graphPaused) AppendLiveSample(sample);
        }

        private void AppendLiveSample(TelemetrySample sample)
        {
            double x = (sample.Time - graphStartTime.Value).TotalSeconds;
            var window = graphSamples.Where(s => (sample.Time - s.Time).TotalSeconds <= 1.0).ToArray();
            thrustTimeChart.Series["Raw"].Points.AddXY(x, sample.Thrust);
            thrustTimeChart.Series["Median"].Points.AddXY(x, Median(window.Select(s => s.Thrust)));
            throttleTimeChart.Series["Throttle"].Points.AddXY(x, sample.Pulse);
            powerTimeChart.Series["Raw"].Points.AddXY(x, sample.Power);
            powerTimeChart.Series["Median"].Points.AddXY(x, Median(window.Select(s => s.Power)));
            voltageTimeChart.Series["Voltage"].Points.AddXY(x, sample.Voltage);
            currentTimeChart.Series["Raw"].Points.AddXY(x, sample.Current);
            currentTimeChart.Series["Median"].Points.AddXY(x, Median(window.Select(s => s.Current)));
            efficiencyTimeChart.Series["Raw"].Points.AddXY(x, sample.Efficiency);
            efficiencyTimeChart.Series["Median"].Points.AddXY(x, Median(window.Select(s => s.Efficiency)));
            cellsTimeChart.Series["F1"].Points.AddXY(x, sample.F1);
            cellsTimeChart.Series["F2"].Points.AddXY(x, sample.F2);
            cellsTimeChart.Series["F3"].Points.AddXY(x, sample.F3);

            double minX = Math.Max(0, x - 60);
            double maxX = Math.Max(60, x);
            foreach (Chart chart in timeCharts)
            {
                chart.ChartAreas[0].AxisX.Minimum = minX;
                chart.ChartAreas[0].AxisX.Maximum = maxX;
                foreach (Series series in chart.Series)
                    while (series.Points.Count > 0 && series.Points[0].XValue < minX) series.Points.RemoveAt(0);
            }
        }

        private void RebuildLiveChart()
        {
            foreach (Chart chart in timeCharts)
                foreach (Series series in chart.Series) series.Points.Clear();
            foreach (var sample in graphSamples) AppendLiveSample(sample);
        }

        private static double Median(IEnumerable<double> source)
        {
            double[] values = source.OrderBy(v => v).ToArray();
            if (values.Length == 0) return 0;
            int middle = values.Length / 2;
            return values.Length % 2 == 0 ? (values[middle - 1] + values[middle]) / 2.0 : values[middle];
        }

        private void ClearGraphs()
        {
            graphPaused = false;
            if (pauseGraphButton != null) pauseGraphButton.Text = "Pause";
            graphSamples.Clear();
            graphStartTime = null;
            foreach (Chart chart in timeCharts)
                foreach (Series series in chart.Series) series.Points.Clear();
            graphStatusLabel.Text = "Graphs cleared; waiting for telemetry";
        }

        private void updateVisuals()
        {
            if (serialPort1.IsOpen)
            {
                connectionButton.Text = "Disconnect";
                portComboBox.Enabled = false;
                statusLabel.Text = "Connected";
                statusLabel.ForeColor = Color.Green;
                serialTextBox.Enabled = true;
                dashboardGroupBox.Enabled = true;
            }
            else
            {
                connectionButton.Text = "Connect";
                portComboBox.Enabled = true;
                statusLabel.Text = "Disconnected";
                statusLabel.ForeColor = Color.Red;
                serialTextBox.Enabled = false;
                dashboardGroupBox.Enabled = false;
            }
        }

        private void timer1_Tick(object sender, EventArgs e)
        {
            // send pulse value to controller periodically
            // also check if the serial port is disconnected or no
            try
            {
                serialPort1.Write("P" + pulseNumericBox.Value.ToString() + "\n");
                //richTextBox1.AppendText(DateTime.Now.ToString("HH:mm:ss:fff") + " Sent " + pulseNumericBox.Value.ToString() + "\n");
            }
            catch (Exception ex)
            {
                // exception when writing to serial
                serialPort1.Close();
                updateVisuals();

                timer1.Enabled = false;

                // richTextBox1.AppendText(DateTime.Now.ToString("HH:mm:ss:fff") + " " + ex.Message + "\n");
            }
        }

        private void portRefreshButton_Click(object sender, EventArgs e)
        {
            // refresh available serial ports
            string[] availablePorts = SerialPort.GetPortNames();
            portComboBox.Items.Clear();
            portComboBox.Items.AddRange(availablePorts);

            if (portComboBox.Text == "" && portComboBox.Items.Count > 0)
            {
                try
                {
                    portComboBox.SelectedIndex = 0;
                }
                catch (Exception ex)
                {
                    richTextBox1.AppendText(DateTime.Now.ToString("HH:mm:ss:fff") + " " + ex.Message + "\n");
                }
            }
        }

        private void connectionButton_Click(object sender, EventArgs e)
        {
            if (serialPort1.IsOpen)
            {
                try
                {
                    serialPort1.Write("P1000" + "\n");  // Failsafe: try to set pwm to 1000 before disconnecting.
                    serialPort1.Close();
                }
                catch (Exception ex)
                {
                    richTextBox1.AppendText(DateTime.Now.ToString("HH:mm:ss:fff") + " " + ex.Message + "\n");
                }
            }
            else
            {
                try
                {
                    // establish the connection
                    serialPort1.PortName = portComboBox.Text;
                    serialPort1.Open();

                    richTextBox1.Clear(); // clear the monitor
                    ClearGraphs();

                    pulseNumericBox.Value = 1000; // set the pulse to 0%

                    timer1.Enabled = true; // enable timeout timer
                }
                catch (Exception ex)
                {
                    richTextBox1.AppendText(DateTime.Now.ToString("HH:mm:ss:fff") + " " + ex.Message + "\n");
                }
            }
            updateVisuals();
        }

        private void richTextBox1_TextChanged(object sender, EventArgs e)
        {
            // set the current caret position to the end
            richTextBox1.SelectionStart = richTextBox1.Text.Length;
            // scroll it automatically
            richTextBox1.ScrollToCaret();
        }

        private void serialTextBox_KeyPress(object sender, KeyPressEventArgs e)
        {
            if (e.KeyChar == '\r') // pressed enter
            {
                try
                {
                    serialPort1.Write(serialTextBox.Text + "\n");
                }
                catch (Exception ex)
                {
                    richTextBox1.AppendText(DateTime.Now.ToString("HH:mm:ss:fff") + " " + ex.Message + "\n");
                    serialPort1.Close();
                    updateVisuals();
                }
                serialTextBox.Clear();
            }
        }

        private string rxBuffer = "";
        private readonly object serialLock = new object();
        private void serialPort1_DataReceived(object sender, SerialDataReceivedEventArgs e)
        {
            lock (serialLock)
            {
                try
                {
                    if (!serialPort1.IsOpen) return;
                    // Non-blocking read of whatever bytes have arrived
                    rxBuffer += serialPort1.ReadExisting();
                    // Process all complete lines terminated by '\n'
                    int newlineIndex;
                    while ((newlineIndex = rxBuffer.IndexOf('\n')) >= 0)
                    {
                        string data = rxBuffer.Substring(0, newlineIndex).TrimEnd('\r');
                        rxBuffer = rxBuffer.Substring(newlineIndex + 1);
                        if (!string.IsNullOrEmpty(data))
                        {
                            DateTime receivedAt = DateTime.Now;
                            string timestamp = receivedAt.ToString("HH:mm:ss:fff");
                            string message = $"{timestamp} {data}\n";
                            if (richTextBox1.IsHandleCreated)
                            {
                                richTextBox1.BeginInvoke(new Action(() =>
                                {
                                    richTextBox1.AppendText(message);
                                    AddTelemetryToGraphs(data, receivedAt);
                                }));
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    if (!serialPort1.IsOpen) return;
                    string timestamp = DateTime.Now.ToString("HH:mm:ss:fff");
                    string errorMessage = $"{timestamp} {ex.Message}\n";
                    if (richTextBox1.IsHandleCreated)
                    {
                        richTextBox1.BeginInvoke(new Action(() =>
                        {
                            richTextBox1.AppendText(errorMessage);
                        }));
                    }
                }
            }
        }

        private void clearButton_Click(object sender, EventArgs e)
        {
            var confirmResult = MessageBox.Show(
                "Clear the terminal?",
                "",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning,
                MessageBoxDefaultButton.Button2);
            if (confirmResult == DialogResult.Yes)
            {
                richTextBox1.Clear();
            }
        }

        private void infoButton_Click(object sender, EventArgs e)
        {
            MessageBox.Show(
                "UAS Thrustlink\n\nCharles Surianto\nOctober 2023",
                "",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
        }

        private void pulseNumericBox_ValueChanged(object sender, EventArgs e)
        {
            pulseTrackBar.Value = (int)pulseNumericBox.Value;
        }

        private void pulseTrackBar_ValueChanged(object sender, EventArgs e)
        {
            pulseNumericBox.Value = pulseTrackBar.Value;
        }

        private void saveButton_Click(object sender, EventArgs e)
        {
            saveFileDialog1.Filter = "CSV file (*.csv)|*.csv";
            saveFileDialog1.DefaultExt = "csv";
            saveFileDialog1.AddExtension = true;
            saveFileDialog1.ShowDialog();
        }

        private void saveFileDialog1_FileOk(object sender, CancelEventArgs e)
        {
            using (var writer = new StreamWriter(saveFileDialog1.FileName, false, Encoding.UTF8))
            {
                writer.WriteLine("Timestamp,Throttle,V,C,F1,F2,F3,F4,F5,F6,Message");
                foreach (string line in richTextBox1.Lines)
                {
                    if (string.IsNullOrWhiteSpace(line)) continue;

                    int separator = line.IndexOf(' ');
                    string timestamp = separator >= 0 ? line.Substring(0, separator) : "";
                    string message = separator >= 0 ? line.Substring(separator + 1) : line;
                    var values = new Dictionary<string, string>();
                    string[] parts = message.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
                    for (int i = 0; i + 1 < parts.Length; i++)
                    {
                        string key = parts[i].TrimEnd(':');
                        if (key == "Throttle" || key == "V" || key == "C" ||
                            key == "F1" || key == "F2" || key == "F3" ||
                            key == "F4" || key == "F5" || key == "F6")
                        {
                            values[key] = parts[++i];
                        }
                    }

                    string[] columns = { "Throttle", "V", "C", "F1", "F2", "F3", "F4", "F5", "F6" };
                    string parsedValues = string.Join(",", columns.Select(key =>
                        values.ContainsKey(key) ? ToCsvField(values[key]) : ""));
                    string otherMessage = values.Count > 0 ? "" : message;
                    writer.WriteLine($"{ToCsvField(timestamp)},{parsedValues},{ToCsvField(otherMessage)}");
                }
            }
        }

        private static string ToCsvField(string value)
        {
            return "\"" + value.Replace("\"", "\"\"") + "\"";
        }

        private void dashboardGroupBox_Enter(object sender, EventArgs e)
        {

        }
    }
}
