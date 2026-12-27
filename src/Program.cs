using System;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace OpenBattery
{
    static class Program
    {
        private const string MutexName = "Local\\OpenBattery_SingleInstance";
        private const string ShowEventName = "Local\\OpenBattery_ShowPopup";

        [STAThread]
        static void Main()
        {
            bool createdNew;
            using (var mutex = new Mutex(true, MutexName, out createdNew))
            {
                if (!createdNew)
                {
                    // Signal running instance to show popup immediately
                    try
                    {
                        using (var ev = EventWaitHandle.OpenExisting(ShowEventName))
                            ev.Set();
                    }
                    catch { }
                    return;
                }

                using (var showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName))
                {
                    try
                    {
                        Application.EnableVisualStyles();
                        Application.SetCompatibleTextRenderingDefault(false);
                        Application.Run(new TrayAppContext(showEvent));
                    }
                    catch (Exception ex)
                    {
                        try
                        {
                            File.WriteAllText(
                                Path.Combine(Path.GetTempPath(), "OpenBattery.log"),
                                DateTime.Now.ToString("s") + "\r\n" + ex.ToString());
                        }
                        catch { }
                    }
                }
            }
        }
    }
}
