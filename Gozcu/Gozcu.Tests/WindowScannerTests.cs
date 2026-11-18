using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Xunit;
using Gozcu.Scanner;
using System.Diagnostics;

namespace Gozcu.Tests
{
    public class WindowScannerTests
    {
        [Fact]
        public void HasVisibleWindow_ShouldReturnTrue_ForActiveNotepad()
        {
            using var notepad = Process.Start("notepad.exe");
            System.Threading.Thread.Sleep(1500);

            try
            {
                int pid = notepad.Id;
                bool isVisible = WindowScanner.HasVisibleWindow(pid);
                Assert.True(isVisible, "Açık Not Defteri için görünür pencere true dönmelidir.");
            }
            finally
            {
                if (!notepad.HasExited)
                {
                    notepad.Kill();
                }
            }
        }

        [Fact]
        public void HasVisibleWindow_ShouldReturnFalse_ForHeadlessProcess()
        {
            int dummyPid = 999999;
            bool isVisible = WindowScanner.HasVisibleWindow(dummyPid);
            Assert.False(isVisible, "Penceresiz süreçler için false dönmelidir.");
        }
    }
}
