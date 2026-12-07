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

        // ----------------------- MODULES -Send to Engine ---------------------------------------------
        private void button1_1_MouseDown(object sender, MouseEventArgs e)
        {
            Button b = (Button)sender;
            string buttonModule = b.Name;
            string buttonText = b.Text;
            buttonAction(buttonModule, buttonText, 1);
        }

        private void button1_1_MouseUp(object sender, MouseEventArgs e)
        {
            Button b = (Button)sender;
            string buttonModule = b.Name;
            string buttonText = b.Text;
            buttonAction(buttonModule, buttonText, 0);
        }
                                  
        private void buttonAction(string module, string bTxt, int UpDown)
        {
            int m = Convert.ToInt32(module.Substring(6, 1))-1;
            if (bTxt == "B")
                sensor(1060+m, UpDown);
            else if (bTxt == "TB")
                sensor(1066+m, UpDown);
            else if (bTxt == "Cue")
                sensor(1072+m, UpDown);
            else if (bTxt == "Start")
                sensor(1078+m, UpDown);
            else if (bTxt == "-")
                sensor(1048 + m, -UpDown * (UpDown != 0 ? EncoderStep(m) : 0));   //<---------------------- Contact encoder min (indrukken -stap, loslaten 0; spiegelbeeld van +)
            else if (bTxt == "+")
                sensor(1048 + m, UpDown * (UpDown != 0 ? EncoderStep(m) : 0));    //<---------------------- Contact encoder plus
            else if (bTxt == "o")
                sensor(1054 + m, UpDown);    //<---------------------- Contact encoders switch
        }


        //---------------------- Versnelling module-encoders -----------------------------------------
        // Een echte encoder geeft bij snel draaien grotere stappen. Pan loopt in de engine van 0..1023
        // met 1 per stap, dus zonder versnelling zijn ~500 klikken nodig om naar één kant te gaan.
        // Langzaam (> 250 ms tussen stappen) blijft 1 stap, zodat fijn regelen gewoon kan.
        readonly DateTime[] encoderLast = new DateTime[6];

        int EncoderStep(int m)
        {
            if (m < 0 || m >= encoderLast.Length)
                return 1;
            DateTime now = DateTime.Now;
            double ms = (now - encoderLast[m]).TotalMilliseconds;
            encoderLast[m] = now;
            if (ms < 40) return 16;
            if (ms < 80) return 8;
            if (ms < 150) return 4;
            if (ms < 250) return 2;
            return 1;
        }

        //---------------------- Muiswieltje op de module-encoders ----------------------------------
        // Boven de -, + of o van een module-encoder (buttonN_2EncN, buttonN_1EncP, buttonN_3Enc):
        // elke wieltjesklik = 1 encoderstap, precies zoals een klik op - of + (stap, daarna 0).
        void SetupModuleEncoderWheel()
        {
            for (int n = 1; n <= 6; n++)
            {
                int m = n - 1;
                string[] names = { "button" + n + "_2EncN", "button" + n + "_1EncP", "button" + n + "_3Enc" };
                foreach (string name in names)
                {
                    Control c = Controls.Find(name, true).FirstOrDefault();
                    if (c == null)
                        continue;
                    c.MouseWheel += (s, e) =>
                    {
                        int notches = e.Delta / 120;   // 1 wieltjesklik = 120
                        if (notches == 0)
                            notches = Math.Sign(e.Delta);
                        int dir = notches > 0 ? 1 : -1;
                        for (int i = 0; i < Math.Abs(notches); i++)
                        {
                            sensor(1048 + m, dir * EncoderStep(m));
                            sensor(1048 + m, 0);
                        }
                        HandledMouseEventArgs he = e as HandledMouseEventArgs;
                        if (he != null)
                            he.Handled = true;
                    };
                }
            }
        }

        //---------------------- Faders ------------------------------------------------------------
        // true terwijl de app zelf een fader verzet omdat de engine dat stuurt: dan niet terugsturen
        bool faderFromEngine = false;
        // moment van de laatste eigen faderbeweging per fader: kort daarna de engine-waarde negeren
        readonly DateTime[] faderLocal = new DateTime[6];

        // Na Connect: de eigen faderstanden naar de engine sturen, zoals een surface zonder
        // motorfaders doet. De node is pas na ~1-2 s online (daarvoor gooit de dll sensorwaarden
        // weg), daarom 5 keer, 1 keer per seconde. Dezelfde waarde nog eens sturen kan geen kwaad.
        System.Windows.Forms.Timer faderSyncTimer;
        int faderSyncCount;

        void StartFaderSync()
        {
            faderSyncCount = 0;
            if (faderSyncTimer == null)
            {
                faderSyncTimer = new System.Windows.Forms.Timer();
                faderSyncTimer.Interval = 1000;
                faderSyncTimer.Tick += (s, ev) =>
                {
                    SendAllFaders();
                    if (++faderSyncCount >= 5)
                        faderSyncTimer.Stop();
                };
            }
            faderSyncTimer.Start();
        }

        void SendAllFaders()
        {
            CustomFader.FaderCtrl[] faders = { faderCtrl1, faderCtrl2, faderCtrl3, faderCtrl4, faderCtrl5, faderCtrl6 };
            for (int m = 0; m < faders.Length; m++)
            {
                int value = faders[m].Value;
                if (value <= 5)
                    value = 0;   // zelfde dode zone als bij bewegen
                sensor(1084 + m, value);
            }
        }

        private void picSliders_ValueChanged(object sender, System.EventArgs e)
        {
            if (faderFromEngine)
                return;

            CustomFader.FaderCtrl f = (CustomFader.FaderCtrl)sender;
            string faderModule = f.Name;
            int m = Convert.ToInt32(faderModule.Substring(9, 1))- 1;
            if (m >= 0 && m < faderLocal.Length)
                faderLocal[m] = DateTime.Now;

            // Dode zone onderaan: stand 0..5 telt als helemaal dicht (0), zodat een fader
            // die een tikje boven nul staat de bronkeuze niet blokkeert (fader moet dicht zijn).
            int value = f.Value;
            if (value <= 5)
                value = 0;

            sensor(1084 + m, value);
        }
        //-------------------------- END sending Sensors---------------------------------------------------------------------------------------------------





        //--------------------------------------------------------------------------------------------------------------------------------------------------------
        //-------------------------- Start Recieving Actuators ---------------------------------------------------------------------------------------------------
        //--------------------------------------------------------------------------------------------------------------------------------------------------------
        private void ActColorState(int obje, string Val)
        {
            
            int intVal = 0;

            if (obje > 1035)
                intVal = Convert.ToInt32(Val);
            //Debug.Print(intVal.ToString());
            //if (Val != null) Debug.Print(Val.ToString());



            // ---------------------------- Oled Display Text -------------------------------------------
            if (obje <= 1035 && obje >= 1024)
            {

                for (int t = 1; t < 7; t++)  // Alle modules
                {



                    // Find label by name module nr
                    var displayByName = Controls.Find("labelModule" + t, true).FirstOrDefault();

                    // Alleen bijwerken als regel 1 echt "Mod <nr>" is. Bij ">Source<", "Dump",
                    // "Prog" enz. blijft het laatst bekende modulenummer gewoon staan.
                    if (displayByName != null && obje == 1024 + t - 1)
                    {
                        string line1 = Val.Trim();
                        if (line1.StartsWith("Mod "))
                            displayByName.Text = line1.Substring(4).Trim();
                    }



                    // Find label by name module nr 
                    var displayByNameMod = Controls.Find("label" + t + "_" + 2, true).FirstOrDefault();

                        if (displayByNameMod != null && obje == 1024 + t - 1)
                            displayByNameMod.Text = Val;

                    // Find label by name
                    var displayByNameSrc = Controls.Find("label" + t + "_" + 3, true).FirstOrDefault();

                        if (displayByNameSrc != null && obje == 1030 + t - 1)
                            displayByNameSrc.Text = Val;

                }
            }


            // ---------------------------- Oled Display Labels ---------------------------------
            // Wacht totdat het object langs komt
            // -------------------------------------------------------------------------- 

            else if (obje >= 1138 && obje <= 1191)
            {
                for (int m = 0; m < 7; m++)  // Alle modules
                {
                    // Ga alle labels af, doe dit 9 keer
                    for (int t = 0; t < 9; t++)
                    {
                        // Find label by name
                        Control displayByName = Controls.Find("displayLabel" + m.ToString() + "_" + t.ToString(), true).FirstOrDefault();

                        if (displayByName != null)
                        {
                            // Gevonden label voor het betreffende object
                            int temp = (1138 - 6) + (t * 6) + (m - 1);
                            if (obje == temp)
                            {
                                if (Convert.ToInt32(Val) == 1)
                                {
                                    displayByName.Text = displayByName.Text;
                                    displayByName.ForeColor = Color.White;

                                }
                                else if (Convert.ToInt32(Val) == 0)
                                {
                                    displayByName.Text = displayByName.Text;
                                    displayByName.ForeColor = Color.Black;
                                }
                            }
                        }
                    }
                }
            }

            // ---------------------------- MODULE MOTOR FADERS -------------------------------------------
            else if (obje >= 1084 && obje <= 1090)
            {


                for (int m = 1; m < 7; m++)
                {
                    var dispByNameDBu = Controls.Find("label" + m + "_" + 2, true).FirstOrDefault();

                    if (obje == 1084 + m - 1)
                    {
                        double dBvala = (1023 - intVal) / 20;
                        uint dBvalb = (uint)dBvala;
                        //Debug.Print(dBvala.ToString());
                        dispByNameDBu.Text = dBvalb.ToString() + " dBu";
                        if (dBvalb >50)
                        {
                            dispByNameDBu.Text = "-infdB";
                        }
                    }
                }
                //else if (obje == 1085)
                //    label1_2.Text = intVal.ToString();
                //else if (obje == 1086)
                //    faderCtrl3.Value = intVal;
                //else if (obje == 1087)
                //    faderCtrl4.Value = intVal;
                //else if (obje == 1088)
                //    faderCtrl5.Value = intVal;
                //else if (obje == 1089)
                //    faderCtrl6.Value = intVal;

                if (intVal > 1023) intVal = 1024;
                if (intVal < 1) intVal = 0;

                // Fader op het scherm de stand van de engine laten volgen, zodat scherm en engine
                // het eens zijn (anders kan de engine een fader "open" denken terwijl hij op het
                // scherm dicht staat, en weigert hij een andere source).
                // Niet vlak na een eigen beweging (500 ms), anders vecht de terugkomende waarde met de muis.
                int fi = obje - 1084;
                if (MotorFader == true && fi >= 0 && fi < faderLocal.Length
                    && (DateTime.Now - faderLocal[fi]).TotalMilliseconds > 500)
                    {
                        if (intVal > 1023) intVal = 1024;
                        if (intVal < 1) intVal = 0;

                        CustomFader.FaderCtrl[] faders = { faderCtrl1, faderCtrl2, faderCtrl3, faderCtrl4, faderCtrl5, faderCtrl6 };
                        if (faders[fi].Value != intVal)
                        {
                            faderFromEngine = true;   // niet terugsturen naar de engine
                            try { faders[fi].Value = intVal; }
                            finally { faderFromEngine = false; }
                        }
                    }
                
            }

            // ---------------------------- MODULE VU METERS -------------------------------------------

            var modnr = 0;

            for (var m = 1; m < 7; m = m + 1) // Alle modules
            {
                for (var v = 0; v < 2; v++)   // VU meter links en rechts
                    if (obje == 1036 + modnr + v)
                        VuMeterAsync(intVal, m + "_" + (v + 1));

                modnr = modnr + 2;
            }

            // ---------------------------- MODULE BUTTONS -------------------------------------------
            for (var m = 0; m < 7; m++)
            {
                for (var k = 0; k <= 4; k++)
                {
                    // Find button by name
                    if (obje == 1060 + m - 1 + (k - 1) * 6)
                    {
                        var buttonByName = Controls.Find("button" + m + "_" + k, true).FirstOrDefault() as Button;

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
            }
        }
    }
}