using NAudio.CoreAudioApi;
using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

namespace AxiteSurfaceApp
{
    public partial class ChannelsForm : Form
    {
        // Eigen stand per potmeter (1339..1342); wordt bijgewerkt met wat de engine terugstuurt
        int[] levelMon = { 500, 500, 500, 500 };
        const int MON_STEP = 20;   // stap per klik (van 0..1023)
        // Moment van de laatste eigen verdraaiing per potmeter: kort daarna de (mogelijk oude)
        // waarde van de engine negeren, anders kan die de klik meteen terugdraaien.
        readonly DateTime[] levelMonLocal = new DateTime[4];

        private void buttonCRMmonitor_MouseDown(object sender, MouseEventArgs e)
        {
            UpDownMon(sender, 1);
        }

        private void buttonCRMmonitor_MouseUp(object sender, MouseEventArgs e)
        {
            UpDownMon(sender, 0);
        }

        private void UpDownMon(object sender, int v)
        {
            Button b = (Button) sender;
            string buttonNumber = b.Name.Substring(1, 2);
            string buttonName = b.Name.Substring(3, 6);
            monitorAction(buttonNumber, buttonName, v);
        }


        private void monitorAction(string buttonNumber, string buttonName, int UpDown)
        {
            int m = Convert.ToInt32(buttonNumber) - 1;

            if (buttonName == "button")     //<---------- Button On/Off
                sensor(1230 + m, UpDown);
            else if (buttonName == "butMec" && UpDown == 1)   // alleen bij indrukken, niet ook bij loslaten
            {
                EncoderTurn(m, -MON_STEP);  //<---------- Contact encoder min
            }
            else if (buttonName == "butPec" && UpDown == 1)
            {
                EncoderTurn(m, MON_STEP);   //<---------- Contact encoder plus
            }
        }

        // Muiswieltje boven de -, de + of het percentage van een potmeter: 1 stap per wieltjesklik
        void SetupMonitorWheel()
        {
            for (int n = 1; n <= levelMon.Length; n++)
            {
                int m = n - 1;
                string[] names = { "_" + n.ToString("D2") + "butMec", "_" + n.ToString("D2") + "butPec", "labMpp" + n };
                foreach (string name in names)
                {
                    Control c = Controls.Find(name, true).FirstOrDefault();
                    if (c == null)
                        continue;
                    c.MouseWheel += (s, e) =>
                    {
                        int notches = e.Delta / 120;   // 1 wieltjesklik = 120
                        if (notches == 0)
                            notches = Math.Sign(e.Delta);   // touchpads geven kleinere stapjes
                        EncoderTurn(m, notches * MON_STEP);
                        HandledMouseEventArgs he = e as HandledMouseEventArgs;
                        if (he != null)
                            he.Handled = true;   // het formulier zelf niet laten scrollen
                    };
                }
            }
        }

        private void EncoderTurn(int m, int direction)
        {
            if (m < 0 || m >= levelMon.Length)
                return;
            int level = levelMon[m] + direction;
            if (level > 1023) level = 1023;
            if (level < 0) level = 0;
            levelMon[m] = level;
            levelMonLocal[m] = DateTime.Now;
            sensor(1339 + m, level);
        }


        //--------------------------------------------------------------------------------------------------------------------------------------------------------
        //-------------------------- Start Recieving Actuators ---------------------------------------------------------------------------------------------------
        //--------------------------------------------------------------------------------------------------------------------------------------------------------
        private void ActCRMmonitor(int obje, string Val)
        {
            int intVal = 0;

            if (obje > 1035)
                intVal = Convert.ToInt32(Val);

            //    // ---------------------------- MODULE 1 SWITCHES -------------------------------------------     
            for (int t = 0; t < 12; t++)
            {
                if (obje == 1230 + t - 1 )
                {
                    // Find button by name                    
                    Button buttonByName = Controls.Find("_" + t.ToString("D2") + "button", true).FirstOrDefault() as Button;

                    if (buttonByName != null)
                    {
                        if (intVal == 0)
                            buttonByName.BackColor = Color.White;
                        else if (intVal == 1)
                            buttonByName.BackColor = Color.LightGreen;
                        else if (intVal == 2)
                            buttonByName.BackColor = Color.Tomato;
                        else if (intVal == 3)
                            buttonByName.BackColor = Color.Yellow;
                    }
                }
            }
            for (int t = 0; t < 5; t++)
            {
                if (obje == 1339 + t - 1)
                {
                    // Stand van de engine overnemen, zodat de volgende klik vanaf de echte stand rekent
                    if (t >= 1 && t <= levelMon.Length && (DateTime.Now - levelMonLocal[t - 1]).TotalMilliseconds > 500)
                        levelMon[t - 1] = Math.Max(0, Math.Min(1023, intVal));

                    // Find button by name Potentialmeters                 
                    Button buttonByName = Controls.Find("_" + t.ToString("D2") + "butPec", true).FirstOrDefault() as Button;

                    if (buttonByName != null)
                    {
                        double lv = Math.Round(intVal / 10.23, 0);
                        if (t == 1) labMpp1.Text = lv.ToString() + "%";
                        if (t == 2) labMpp2.Text = lv.ToString() + "%";
                        if (t == 3) labMpp3.Text = lv.ToString() + "%";
                        if (t == 4) labMpp4.Text = lv.ToString() + "%";
                    }
                }
            }
        }
    }
}