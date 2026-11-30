using System.Globalization;
using Gozcu.Data;
using Microsoft.Win32.TaskScheduler;

namespace Gozcu.App
{
    internal enum ScanSchedule { Off, Daily, Weekly, Monthly }

    /// <summary>
    /// GOZ-20 (US-017): Zamanlanmış taramayı Windows Görev Zamanlayıcı'ya kaydeder / siler.
    /// Görev, belirlenen zamanda "Gozcu.App.exe -background" komutunu çalıştırır.
    /// </summary>
    internal static class ScheduledScanService
    {
        private const string TaskName = "Gozcu Zamanlanmis Tarama";
        private const string ScheduleKey = "ScheduledScan";
        private const string TimeKey = "ScheduledScanTime";
        private static readonly CultureInfo Turkish = new("tr-TR");

        /// <summary>Kayıtlı plan (Ayarlar ekranı açılınca gösterilir). Okunamazsa "Kapalı, 12:00".</summary>
        public static (ScanSchedule Schedule, TimeSpan Time) Load()
        {
            try
            {
                var schedule = Enum.TryParse(SettingsStore.Get(ScheduleKey), out ScanSchedule s) ? s : ScanSchedule.Off;
                var time = TimeSpan.TryParse(SettingsStore.Get(TimeKey), CultureInfo.InvariantCulture, out var t)
                    ? t : new TimeSpan(12, 0, 0);
                return (schedule, time);
            }
            catch (Exception ex)
            {
                AppLog.Write("Zamanlanmış tarama ayarı okunamadı: " + ex.Message);
                return (ScanSchedule.Off, new TimeSpan(12, 0, 0));
            }
        }

        /// <summary>Planı uygular: görevi oluşturur/günceller ya da "Kapalı" ise siler.</summary>
        public static bool Apply(ScanSchedule schedule, TimeSpan time, out string message)
        {
            try
            {
                using var taskService = new TaskService();

                if (schedule == ScanSchedule.Off)
                {
                    taskService.RootFolder.DeleteTask(TaskName, exceptionOnNotExists: false);
                }
                else
                {
                    string exePath = Environment.ProcessPath
                        ?? throw new InvalidOperationException("Uygulama yolu bulunamadı.");

                    TaskDefinition definition = taskService.NewTask();
                    definition.RegistrationInfo.Description = "Gözcü zamanlanmış casus yazılım taraması (US-017).";

                    // Yalnızca kullanıcı oturumu açıkken, yönetici izni olmadan: bildirim gösterebilsin.
                    definition.Principal.LogonType = TaskLogonType.InteractiveToken;
                    definition.Principal.RunLevel = TaskRunLevel.LUA;

                    definition.Settings.Priority = System.Diagnostics.ProcessPriorityClass.BelowNormal;
                    definition.Settings.StartWhenAvailable = true;          // kaçırılırsa ilk fırsatta
                    definition.Settings.DisallowStartIfOnBatteries = false;
                    definition.Settings.StopIfGoingOnBatteries = false;
                    definition.Settings.ExecutionTimeLimit = TimeSpan.FromHours(1);
                    definition.Settings.MultipleInstances = TaskInstancesPolicy.IgnoreNew;

                    definition.Triggers.Add(CreateTrigger(schedule, time, DateTime.Now));
                    definition.Actions.Add(new ExecAction(exePath, "-background", AppContext.BaseDirectory));

                    taskService.RootFolder.RegisterTaskDefinition(TaskName, definition);
                }

                SettingsStore.Set(ScheduleKey, schedule.ToString());
                SettingsStore.Set(TimeKey, time.ToString(@"hh\:mm", CultureInfo.InvariantCulture));

                message = Describe(schedule, time, DateTime.Now);
                return true;
            }
            catch (Exception ex)
            {
                AppLog.Write("Zamanlanmış tarama kaydedilemedi: " + ex);
                message = "Plan kaydedilemedi: " + ex.Message;
                return false;
            }
        }

        /// <summary>Haftalık: bugünün günü; aylık: bugünün tarihi (29-31 her ayda olmadığı için en fazla 28).</summary>
        private static Trigger CreateTrigger(ScanSchedule schedule, TimeSpan time, DateTime now)
        {
            DateTime start = now.Date + time;
            return schedule switch
            {
                ScanSchedule.Daily => new DailyTrigger { DaysInterval = 1, StartBoundary = start },
                ScanSchedule.Weekly => new WeeklyTrigger((DaysOfTheWeek)(1 << (int)now.DayOfWeek)) { StartBoundary = start },
                ScanSchedule.Monthly => new MonthlyTrigger(Math.Min(now.Day, 28)) { StartBoundary = start },
                _ => throw new ArgumentOutOfRangeException(nameof(schedule))
            };
        }

        /// <summary>Kullanıcıya gösterilecek açıklama, ör. "Her hafta Pazartesi 14:00".</summary>
        public static string Describe(ScanSchedule schedule, TimeSpan time, DateTime now)
        {
            string clock = time.ToString(@"hh\:mm", CultureInfo.InvariantCulture);
            return schedule switch
            {
                ScanSchedule.Daily => $"Zamanlanmış tarama: her gün {clock}.",
                ScanSchedule.Weekly => $"Zamanlanmış tarama: her hafta {Turkish.DateTimeFormat.GetDayName(now.DayOfWeek)} {clock}.",
                ScanSchedule.Monthly => $"Zamanlanmış tarama: her ayın {Math.Min(now.Day, 28)}. günü {clock}.",
                _ => "Zamanlanmış tarama kapalı."
            };
        }
    }
}