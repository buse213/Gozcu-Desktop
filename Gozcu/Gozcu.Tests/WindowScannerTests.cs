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
        public void GetOpenWindows_ReturnsWindowList()
        {
            // Arrange
            var scanner = new WindowScanner();

            // Act
            var windows = scanner.GetOpenWindows();

            // Assert
            Assert.NotNull(windows);
        }

        [Fact]
        public void HasVisibleWindow_ReturnsBoolean()
        {
            // Arrange
            var scanner = new WindowScanner();

            // Act
            bool hasWindow = scanner.HasVisibleWindow();

            // Assert
            Assert.IsType<bool>(hasWindow);
        }
    }
}
