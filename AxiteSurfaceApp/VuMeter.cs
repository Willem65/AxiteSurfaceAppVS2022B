﻿using System;
using System.Diagnostics;
using System.Linq;
using System.Windows.Forms;

namespace AxiteSurfaceApp
{
    public partial class ChannelsForm : Form
    {
        // ------------------------------------------------------------------------------------
        // VU-meters: 6 modules x links/rechts = 12 meters (pictureBox1_1 .. pictureBox6_2).
        //
        // De engine stuurt per meter een waarde: 148 + dB (dB = -50 .. +5, dus 98 .. 153).
        // VuMeterAsync() zet alleen de DOELWAARDE van die ene meter.
        // Een eigen timer (vuTimer, 25 ms) tekent alle meters:
        //   - omhoog: direct naar de doelwaarde (piek direct zichtbaar)
        //   - omlaag: vloeiend, VU_RELEASE_DB_PER_S dB per seconde (in de tijd, niet per bericht)
        // ------------------------------------------------------------------------------------

        const double VU_RELEASE_DB_PER_S = 12.0;   // terugval-snelheid; groter = sneller zakken
        const int    VU_TIMER_MS         = 25;     // 40 beelden per seconde
        const double VU_FLOOR            = 98.0;   // = -50 dB, laagste waarde van de engine

        readonly double[] vuTarget = Enumerable.Repeat(VU_FLOOR, 12).ToArray();
        readonly double[] vuShown  = Enumerable.Repeat(VU_FLOOR, 12).ToArray();
        readonly PictureBox[] vuBox = new PictureBox[12];
        Timer vuTimer;
        readonly Stopwatch vuClock = new Stopwatch();

        // Schaal van de meterafbeelding (zelfde punten als de oude CorrTabel):
        // waarde van de engine -> breedte in pixels (+4). Tussen de punten wordt geïnterpoleerd.
        static readonly double[] vuScaleIn  = {  92, 103, 111, 114, 116, 117, 119, 120, 121, 123, 125, 127, 129, 130, 131, 132, 133, 134, 135, 136, 137, 138, 139, 140, 141, 142, 143, 144, 145, 146, 147 };
        static readonly double[] vuScaleOut = {   4,   5,   6,   7,   8,   9,  10,  11,  12,  13,  14,  16,  18,  19,  21,  22,  23,  24,  25,  27,  28,  29,  30,  31,  32,  33,  34,  36,  38,  39,  40 };

        // Bij het opstarten: alle meters op nul (in de designer zijn ze 20 px breed = halverwege)
        void VuMetersReset()
        {
            for (int m = 1; m <= 6; m++)
                for (int lr = 1; lr <= 2; lr++)
                {
                    string boxNr = m + "_" + lr;
                    int idx = VuIndex(boxNr);
                    vuBox[idx] = Controls.Find("pictureBox" + boxNr, true).FirstOrDefault() as PictureBox;
                    if (vuBox[idx] != null)
                        vuBox[idx].Width = 0;
                }
        }

        // Wordt aangeroepen voor elke binnengekomen VU-waarde (boxNr = "1_1" .. "6_2")
        public void VuMeterAsync(int intVal, string boxNr)
        {
            int idx = VuIndex(boxNr);
            if (idx < 0)
                return;

            if (vuBox[idx] == null)
                vuBox[idx] = Controls.Find("pictureBox" + boxNr, true).FirstOrDefault() as PictureBox;

            vuTarget[idx] = intVal;

            if (vuTimer == null)
            {
                vuTimer = new Timer();
                vuTimer.Interval = VU_TIMER_MS;
                vuTimer.Tick += VuTimer_Tick;
                vuClock.Start();
                vuTimer.Start();
            }
        }

        // "3_2" -> (3-1)*2 + (2-1) = 5
        static int VuIndex(string boxNr)
        {
            if (boxNr == null || boxNr.Length != 3)
                return -1;
            int m = boxNr[0] - '1';
            int lr = boxNr[2] - '1';
            if (m < 0 || m > 5 || lr < 0 || lr > 1)
                return -1;
            return m * 2 + lr;
        }

        void VuTimer_Tick(object sender, EventArgs e)
        {
            double dt = vuClock.Elapsed.TotalSeconds;
            vuClock.Restart();
            if (dt > 0.2) dt = 0.2;   // na een hapering niet in één keer leeg vallen

            for (int i = 0; i < 12; i++)
            {
                if (vuTarget[i] >= vuShown[i])
                    vuShown[i] = vuTarget[i];                                       // attack: direct
                else
                    vuShown[i] = Math.Max(vuTarget[i], vuShown[i] - VU_RELEASE_DB_PER_S * dt);  // release: vloeiend

                PictureBox pb = vuBox[i];
                if (pb != null)
                {
                    int w = (int)Math.Round(VuScale(vuShown[i])) - 4;
                    if (w < 0) w = 0;
                    if (pb.Width != w)
                        pb.Width = w;
                }
            }
        }

        // Lineair interpoleren in de schaaltabel
        static double VuScale(double v)
        {
            if (v <= vuScaleIn[0]) return vuScaleOut[0];
            int last = vuScaleIn.Length - 1;
            if (v >= vuScaleIn[last]) return vuScaleOut[last];
            for (int i = 1; i <= last; i++)
            {
                if (v <= vuScaleIn[i])
                {
                    double f = (v - vuScaleIn[i - 1]) / (vuScaleIn[i] - vuScaleIn[i - 1]);
                    return vuScaleOut[i - 1] + f * (vuScaleOut[i] - vuScaleOut[i - 1]);
                }
            }
            return vuScaleOut[last];
        }
    }
}
