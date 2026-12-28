using Avalonia.Animation;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using VesperApp.Models;

namespace VesperApp.Services
{
    public class EXG1292Parser : IDisposable
    {
        const byte Header = 0xC0;

        private string Filename;
        private bool IsOpened;

        private List<string>? csv_lines;

        /// <param name="gain">ADS1292 gain code the recording was made with (<see cref="ExgGain"/>, from the header's
        /// Config0); above 7 (<see cref="ExgGain.Unknown"/>) = x1.</param>
        public EXG1292Parser(string filename, byte[] data, DateTime dtStart, uint gain, uint us_sample)
        { 
            if(data == null) throw new ArgumentNullException("data");

            if (data.Length == 0) throw new ArgumentException("Data Cannot be empty");

            Filename = filename;

            csv_lines = new List<string>();
            csv_lines.Add(EXG1292RecordLine.HeaderText());

            int index = 0;
            DateTime ts = dtStart;
            double __gain = 1.0;

            if(gain <= 0x07)
            {
                __gain = EXGGainOptions.ToMultiplier((byte)gain);
            }
            /// Data from SPI looks like this: 
            /// 1100 RNPN PII0 0000 0000 0000
            while(index < data.Length)
            {
                byte b = (byte)(data[index] & 0xF0);
                if (b == Header && index + 9 < data.Length)
                {
                    index++;
                    EXG1292RecordLine line = new EXG1292RecordLine();
                    ts = ts.Add(TimeSpan.FromMicroseconds(us_sample));
                    line.Header = Header;
                    line.Timestamp = ts;
                    // STAT bits 3..0 = RLD, IN2N, IN2P, IN1N in the first status byte (IN1P is bit 7 of the second).
                    // They were taken from b, whose low nibble is masked off above: always False (found 2026-12-28).
                    byte loff1 = (byte)(data[index - 1] & 0x0F);
                    byte loff2 = (byte)data[index++];
                    index++;

                    line.LOFFRLD = ((loff1 & (byte)(1 << 3)) != 0);
                    line.LOFF2N = ((loff1 & (byte)(1 << 2)) != 0);
                    line.LOFF2P = ((loff1 & (byte)(1 << 1)) != 0);
                    line.LOFF1N = ((loff1 & (byte)(1 << 0)) != 0);
                    line.LOFF1P = ((loff2 & (byte)(1 << 7)) != 0);

                    Int32 cha1_raw = Utils.FromBytesS24bitMSB(data, index);
                    index += 3;
                    Int32 cha2_raw = Utils.FromBytesS24bitMSB(data, index);
                    index += 3;

                    // FromBytesS24bitMSB returns the code << 8; full scale is 2.42 V / gain at 2^23
                    line.CH1 = ExgGain.MicroVolts24(cha1_raw >> 8, 2420000.0, __gain);
                    line.CH2 = ExgGain.MicroVolts24(cha2_raw >> 8, 2420000.0, __gain);

                    csv_lines.Add(line.ToString());
                }
                else
                {
                    // Not a sample (the firmware read the converter out of step, backlog F3): no row, but the record
                    // still stands for one sample period, so the rows after it keep their time.
                    index += 9;
                    ts = ts.Add(TimeSpan.FromMicroseconds(us_sample));
                }
            }
        }

        public void Dispose()
        {
            if (csv_lines != null)
            {
                csv_lines.Clear();
                csv_lines = null;
            }
        }

        public void WriteFile()      // synchronous: callers (Auto Decode) count the CSV as written when this returns
        {
            if(csv_lines == null) { return; }
            if(csv_lines.Count < 2) { return; }

            try
            {
                string fname = Filename + ".csv";
                if (File.Exists(fname) == true)
                {
                    File.Delete(fname);
                }

                File.AppendAllLines(fname, csv_lines);
                IsOpened = true;
            }
            catch (Exception ex)
            {
                IsOpened = false;
            }
            IsOpened = false;            
        }
    }





    internal class EXG1292RecordLine
    {
        public byte Header { get; set; }
        public DateTime Timestamp { get; set; }
        public bool LOFF1P {  get; set; }
        public bool LOFF1N { get; set; }
        public bool LOFF2P { get; set; }
        public bool LOFF2N { get; set; }
        public bool LOFFRLD { get; set; }

        public double CH1 { get; set; }
        public double CH2 { get; set; }

        public static string HeaderText()
        {
            string mysep = Utils.GetSeparator();
            return $"Date{mysep}Time{mysep}CH1[uV]{mysep}CH1+{mysep}CH1-{mysep}CH2[uV]{mysep}CH2+{mysep}CH2-{mysep}RLD OFF";
        }

        public override string ToString()
        {
            if (Header != 0xC0) return "Bad Row";
            string mysep = Utils.GetSeparator() ;

            return Timestamp.ToShortDateString() + mysep +
                Timestamp.ToString("HH:mm:ss.FFF") + mysep +
                CH1.ToString("F4") + mysep +
                LOFF1P.ToString() + mysep +
                LOFF1N.ToString() + mysep +
                CH2.ToString("F4") + mysep +
                LOFF2P.ToString() + mysep +
                LOFF2N.ToString() + mysep + 
                LOFFRLD.ToString();
        }
    }
}
