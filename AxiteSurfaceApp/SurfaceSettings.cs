using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace AxiteSurfaceApp
{
    public partial class ChannelsForm : Form
    {
        // ------------------------------------------------------------------------------------
        // Instellingen onthouden in AxiteSurfaceApp.ini naast de exe (bin\Debug):
        //   ip=192.168.1.117
        //   surface=1285
        //
        // Meerdere apps tegelijk: elke app claimt bij Connect een Windows-mutex
        // "AxiteSurfaceApp_Surface_<nr>". Een volgende app ziet bij het opstarten welke
        // nummers bezet zijn en stelt het eerstvolgende vrije nummer voor.
        // Windows geeft de mutex vanzelf vrij als de app stopt (ook bij een crash).
        // ------------------------------------------------------------------------------------

        const int DEFAULT_SURFACE = 1285;
        Mutex surfaceMutex;   // blijft vastgehouden zolang deze app draait

        static string SettingsFile
        {
            get { return Path.Combine(Application.StartupPath, "AxiteSurfaceApp.ini"); }
        }

        static string SurfaceMutexName(int nr)
        {
            return "AxiteSurfaceApp_Surface_" + nr;
        }

        // Is dit surface-nummer al in gebruik door een andere draaiende app?
        static bool SurfaceInUse(int nr)
        {
            try
            {
                using (Mutex.OpenExisting(SurfaceMutexName(nr)))
                    return true;
            }
            catch (WaitHandleCannotBeOpenedException)
            {
                return false;
            }
            catch (UnauthorizedAccessException)
            {
                return true;   // bestaat, maar van een ander account: als bezet beschouwen
            }
        }

        // Bij het opstarten: IP en surface-nummer uit het bestand, nummer ophogen als het bezet is
        void LoadSettings()
        {
            string ip = null;
            int surface = DEFAULT_SURFACE;

            try
            {
                if (File.Exists(SettingsFile))
                {
                    foreach (string line in File.ReadAllLines(SettingsFile))
                    {
                        int eq = line.IndexOf('=');
                        if (eq <= 0) continue;
                        string key = line.Substring(0, eq).Trim().ToLowerInvariant();
                        string val = line.Substring(eq + 1).Trim();
                        if (key == "ip" && val.Length > 0)
                            ip = val;
                        else if (key == "surface")
                        {
                            int n;
                            if (int.TryParse(val, out n) && n >= 1 && n <= 65535)
                                surface = n;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine("LoadSettings: " + ex.Message);
            }

            while (surface < 65535 && SurfaceInUse(surface))
                surface++;

            if (ip != null)
                comboBox1.Text = ip;
            surfaceNr.Text = surface.ToString();
        }

        // Bij Connect: surface-nummer claimen. false = al in gebruik door een andere app.
        bool ClaimSurface(int nr)
        {
            bool createdNew;
            Mutex m = new Mutex(true, SurfaceMutexName(nr), out createdNew);
            if (!createdNew)
            {
                m.Dispose();
                return false;
            }
            surfaceMutex = m;
            return true;
        }

        // Bij Connect: IP altijd opslaan; surface-nummer alleen als dit de enige draaiende app is
        // (zodat een tweede app het "basis"-nummer niet overschrijft).
        void SaveSettings(string ip, int surface)
        {
            try
            {
                int surfaceToSave = surface;
                string old = null;
                if (File.Exists(SettingsFile))
                {
                    foreach (string line in File.ReadAllLines(SettingsFile))
                        if (line.Trim().ToLowerInvariant().StartsWith("surface="))
                            old = line.Trim().Substring(8).Trim();
                }

                bool otherAppRunning = Process.GetProcessesByName(Process.GetCurrentProcess().ProcessName).Length > 1;
                int oldNr;
                if (otherAppRunning && old != null && int.TryParse(old, out oldNr))
                    surfaceToSave = oldNr;

                File.WriteAllLines(SettingsFile, new[] { "ip=" + ip, "surface=" + surfaceToSave });
            }
            catch (Exception ex)
            {
                Debug.WriteLine("SaveSettings: " + ex.Message);
            }
        }
    }
}
