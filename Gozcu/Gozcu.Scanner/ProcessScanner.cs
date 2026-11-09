using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Diagnostics;
using Gozcu.Scanner.Models;

namespace Gozcu.Scanner
{
    public class ProcessScanner
    {
        public Process[] GetRunningProcesses()
        {
            return Process.GetProcesses();
        }

        public List<ProcessInfo> GetProcessInfos()
        {
            List<ProcessInfo> processes = new List<ProcessInfo>();
            foreach (Process process in Process.GetProcesses())
            {
                int pid = process.Id;
                string name = process.ProcessName;
                string? path = null;

                try
                {
                    path = process.MainModule?.FileName;
                }
                catch (Exception)
                {
                    path = null;
                }

                processes.Add(new ProcessInfo(pid, name, path));
            }

            return processes;
        }
    }
}
