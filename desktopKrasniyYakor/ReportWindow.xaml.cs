using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using desktopKrasniyYakor.Models;
using Newtonsoft.Json;
using OfficeOpenXml;
using Supabase;
using Supabase.Gotrue;

namespace desktopKrasniyYakor
{
    public partial class ReportWindow : Window
    {
        // ==================== ПОЛЯ ====================
        private readonly Supabase.Client _supabase;
        private readonly User _currentUser;
        private List<DefectRecord> _records;
        private List<RecordDefect> _recordDefects;
        private List<Defect> _defects;

        // Константы
        private const string SUPABASE_URL = "https://rjnvuainnsndymlnvdal.supabase.co";
        private const string SUPABASE_KEY = "sb_publishable_wBWK4lvQoDTCoHOFZMtl7A_TsycEzvP";
        private const string SERVICE_ROLE_KEY = "eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9.eyJpc3MiOiJzdXBhYmFzZSIsInJlZiI6InJqbnZ1YWlubnNuZHltbG52ZGFsIiwicm9sZSI6InNlcnZpY2Vfcm9sZSIsImlhdCI6MTc3MzIxNDc5OSwiZXhwIjoyMDg4NzkwNzk5fQ.CQUUFx79r794k8H_rX3LBsUf9XvLZ9AWQ1NpEW40ODM";

        // ==================== КОНСТРУКТОР ====================
        public ReportWindow(Supabase.Client supabaseClient, User user)
        {
            InitializeComponent();
            _supabase = supabaseClient;
            _currentUser = user;
            InitializeWindow();
        }

        // ==================== ИНИЦИАЛИЗАЦИЯ ====================
        private void InitializeWindow()
        {
            dpStartDate.SelectedDate = new DateTime(DateTime.Now.Year, 1, 1);
            dpEndDate.SelectedDate = DateTime.Now;
            txtUserInfo.Text = $"Пользователь: {_currentUser.Email}";

            // Загружаем данные
            LoadReports();
            _ = LoadDefectsList();
            _ = LoadUsersList();
        }

        // ==================== ЗАГРУЗКА ОСНОВНЫХ ДАННЫХ ====================
        private async void LoadReports()
        {
            try
            {
                SetStatus("Загрузка данных...");

                var (startDate, endDate) = GetDateRange();
                string shiftFilter = GetSelectedShift();

                await LoadDataFromDatabase(startDate, endDate);
                await ProcessAndDisplayReports(shiftFilter);

                SetStatus($"Данные загружены. Период: {FormatDate(startDate)} - {FormatDate(endDate.AddDays(-1))}");
            }
            catch (Exception ex)
            {
                ShowError($"Ошибка загрузки данных: {ex.Message}");
                SetStatus("Ошибка загрузки данных");
            }
        }

        private (DateTime startDate, DateTime endDate) GetDateRange()
        {
            DateTime startDate = dpStartDate.SelectedDate ?? DateTime.Now.AddMonths(-3);
            DateTime endDate = dpEndDate.SelectedDate ?? DateTime.Now;
            return (startDate, endDate.AddDays(1));
        }

        private string GetSelectedShift()
        {
            return (cmbShift.SelectedItem as ComboBoxItem)?.Content.ToString() ?? "Все смены";
        }

        private async Task LoadDataFromDatabase(DateTime startDate, DateTime endDate)
        {
            var recordsResponse = await _supabase
                .From<DefectRecord>()
                .Where(x => x.CreatedAt >= startDate && x.CreatedAt < endDate)
                .Get();
            _records = recordsResponse.Models;

            var recordDefectsResponse = await _supabase.From<RecordDefect>().Get();
            _recordDefects = recordDefectsResponse.Models;

            var defectsResponse = await _supabase.From<Defect>().Get();
            _defects = defectsResponse.Models.OrderBy(d => d.SortOrder).ToList();
        }

        // ==================== ОБРАБОТКА ДАННЫХ ====================
        private async Task ProcessAndDisplayReports(string shiftFilter)
        {
            await Task.Run(() =>
            {
                var recordDefectsDict = BuildRecordDefectsDictionary();
                var filteredRecords = ApplyShiftFilter(_records, shiftFilter);

                var summaryData = BuildSummaryReport(filteredRecords, recordDefectsDict);
                var monthlyData = BuildMonthlyReport(filteredRecords, recordDefectsDict);

                Dispatcher.Invoke(() =>
                {
                    dgSummaryReport.ItemsSource = summaryData;
                    dgMonthlyStats.ItemsSource = monthlyData;
                });
            });
        }

        private Dictionary<Guid, List<(int defectId, int count)>> BuildRecordDefectsDictionary()
        {
            return _recordDefects
                .GroupBy(rd => rd.RecordId)
                .ToDictionary(g => g.Key, g => g.Select(rd => (rd.DefectId, rd.DefectCount)).ToList());
        }

        private List<DefectRecord> ApplyShiftFilter(List<DefectRecord> records, string shiftFilter)
        {
            if (shiftFilter == "Все смены")
                return records;

            string shiftCode = shiftFilter.Replace("Смена ", "");
            return records.Where(r => r.Shift == shiftCode).ToList();
        }

        private List<SummaryReportItem> BuildSummaryReport(
            List<DefectRecord> records,
            Dictionary<Guid, List<(int defectId, int count)>> recordDefectsDict)
        {
            // Инициализируем все дефекты нулями
            var defectTotals = _defects.ToDictionary(d => d.Id, d => new Dictionary<string, int>
            {
                {"А", 0}, {"Б", 0}, {"В", 0}, {"Г", 0}
            });

            // Заполняем данные из записей
            foreach (var record in records)
            {
                if (!recordDefectsDict.ContainsKey(record.Id)) continue;

                foreach (var defect in recordDefectsDict[record.Id])
                {
                    if (defectTotals.ContainsKey(defect.defectId))
                    {
                        defectTotals[defect.defectId][record.Shift] += defect.count;
                    }
                }
            }

            // Формируем результат
            return _defects.OrderBy(d => d.SortOrder).Select(defect => new SummaryReportItem
            {
                DefectName = defect.Name,
                ShiftA = defectTotals[defect.Id]["А"],
                ShiftB = defectTotals[defect.Id]["Б"],
                ShiftV = defectTotals[defect.Id]["В"],
                ShiftG = defectTotals[defect.Id]["Г"]
            }).ToList();
        }

        private List<MonthlyStatItem> BuildMonthlyReport(
            List<DefectRecord> records,
            Dictionary<Guid, List<(int defectId, int count)>> recordDefectsDict)
        {
            var monthlyData = new Dictionary<string, MonthlyStatItem>();

            foreach (var record in records)
            {
                string monthKey = record.CreatedAt.ToString("yyyy-MM");
                string monthName = FormatMonth(record.CreatedAt);

                if (!monthlyData.ContainsKey(monthKey))
                {
                    monthlyData[monthKey] = new MonthlyStatItem { Month = monthName };
                }

                int totalDefects = recordDefectsDict.ContainsKey(record.Id)
                    ? recordDefectsDict[record.Id].Sum(d => d.count)
                    : 0;

                var item = monthlyData[monthKey];
                switch (record.Shift)
                {
                    case "А": item.ShiftA += totalDefects; break;
                    case "Б": item.ShiftB += totalDefects; break;
                    case "В": item.ShiftV += totalDefects; break;
                    case "Г": item.ShiftG += totalDefects; break;
                }
            }

            return monthlyData.Values.OrderBy(x => x.Month).ToList();
        }

        // ==================== ДЕТАЛИЗАЦИЯ ПО СМЕНАМ ====================
        private async void CmbShiftDetail_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            await LoadShiftDetail();
        }

        private async Task LoadShiftDetail()
        {
            try
            {
                SetStatus("Загрузка детализации...");

                var selectedShift = (cmbShiftDetail.SelectedItem as ComboBoxItem)?.Tag?.ToString();
                if (string.IsNullOrEmpty(selectedShift)) return;

                var (startDate, endDate) = GetDateRange();

                var filteredRecords = _records?
                    .Where(r => r.Shift == selectedShift && r.CreatedAt >= startDate && r.CreatedAt < endDate)
                    .ToList() ?? new List<DefectRecord>();

                var defectDict = _defects.ToDictionary(d => d.Id, d => d.Name);
                var recordDefectsDict = BuildRecordDefectsDictionary();

                var detailData = new List<ShiftDetailItem>();

                foreach (var record in filteredRecords)
                {
                    if (!recordDefectsDict.ContainsKey(record.Id)) continue;

                    foreach (var defect in recordDefectsDict[record.Id])
                    {
                        detailData.Add(new ShiftDetailItem
                        {
                            Date = record.CreatedAt,
                            BatchNumber = record.BatchNumber,
                            DefectName = defectDict.ContainsKey(defect.defectId) ? defectDict[defect.defectId] : "Неизвестный дефект",
                            DefectCount = defect.count,
                            Notes = record.Notes ?? ""
                        });
                    }
                }

                Dispatcher.Invoke(() =>
                {
                    dgShiftDetail.ItemsSource = detailData.OrderByDescending(x => x.Date).ToList();
                });

                SetStatus($"Загружено {detailData.Count} записей для смены {selectedShift}");
            }
            catch (Exception ex)
            {
                ShowError($"Ошибка загрузки детализации: {ex.Message}");
                SetStatus("Ошибка загрузки");
            }
        }

        // ==================== УПРАВЛЕНИЕ ДЕФЕКТАМИ ====================
        private async void BtnAddDefect_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(txtDefectCode.Text))
                {
                    ShowWarning("Введите код дефекта");
                    return;
                }

                if (string.IsNullOrWhiteSpace(txtDefectName.Text))
                {
                    ShowWarning("Введите название дефекта");
                    return;
                }

                string category = (cmbDefectCategory.SelectedItem as ComboBoxItem)?.Content.ToString();
                int sortOrder = int.TryParse(txtSortOrder.Text, out var order) ? order : 100;

                var newDefect = new
                {
                    code = txtDefectCode.Text.Trim().ToUpper(),
                    name = txtDefectName.Text.Trim(),
                    category = category,
                    sort_order = sortOrder,
                    is_active = true,
                    created_at = DateTime.Now
                };

                using (var httpClient = CreateHttpClient())
                {
                    string json = JsonConvert.SerializeObject(newDefect);
                    var content = new StringContent(json, Encoding.UTF8, "application/json");

                    var response = await httpClient.PostAsync($"{SUPABASE_URL}/rest/v1/defects", content);

                    if (response.IsSuccessStatusCode)
                    {
                        SetDefectStatus("✅ Дефект успешно добавлен!", true);
                        txtDefectCode.Text = "";
                        txtDefectName.Text = "";
                        txtSortOrder.Text = "100";
                        await LoadDefectsList();
                    }
                    else
                    {
                        string error = await response.Content.ReadAsStringAsync();
                        SetDefectStatus($"❌ Ошибка: {error}", false);
                    }
                }
                    
            }
            catch (Exception ex)
            {
                SetDefectStatus($"❌ Ошибка: {ex.Message}", false);
            }
        }

        private async void BtnRefreshDefects_Click(object sender, RoutedEventArgs e)
        {
            await LoadDefectsList();
        }

        private async Task LoadDefectsList()
        {
            try
            {
                using (var httpClient = new HttpClient())
                {
                    httpClient.DefaultRequestHeaders.Add("apikey", SUPABASE_KEY);

                    var response = await httpClient.GetAsync($"{SUPABASE_URL}/rest/v1/defects?select=*&order=sort_order.asc");
                    string content = await response.Content.ReadAsStringAsync();

                    var defects = JsonConvert.DeserializeObject<List<DefectItem>>(content);
                    dgDefectsList.ItemsSource = defects;

                    SetDefectStatus($"✅ Загружено {defects?.Count ?? 0} дефектов", true);
                }
                
            }
            catch (Exception ex)
            {
                SetDefectStatus($"❌ Ошибка загрузки: {ex.Message}", false);
            }
        }

        // ==================== УПРАВЛЕНИЕ ПОЛЬЗОВАТЕЛЯМИ ====================
        private async void BtnAddUser_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(txtUserEmail.Text))
                {
                    ShowWarning("Введите Email пользователя");
                    return;
                }

                if (string.IsNullOrWhiteSpace(txtUserPassword.Password))
                {
                    ShowWarning("Введите пароль");
                    return;
                }

                if (txtUserPassword.Password != txtUserPasswordConfirm.Password)
                {
                    ShowWarning("Пароли не совпадают");
                    return;
                }

                var newUser = new
                {
                    email = txtUserEmail.Text.Trim(),
                    password = txtUserPassword.Password,
                    user_metadata = new { full_name = txtUserFullName.Text.Trim() }
                };

                using (var httpClient = new HttpClient())
                {
                    httpClient.DefaultRequestHeaders.Add("apikey", SUPABASE_KEY);
                    httpClient.DefaultRequestHeaders.Add("Authorization", $"Bearer {SERVICE_ROLE_KEY}");

                    string json = JsonConvert.SerializeObject(newUser);
                    var content = new StringContent(json, Encoding.UTF8, "application/json");

                    var response = await httpClient.PostAsync($"{SUPABASE_URL}/auth/v1/admin/users", content);

                    if (response.IsSuccessStatusCode)
                    {
                        SetUserStatus("✅ Пользователь успешно добавлен!", true);
                        txtUserEmail.Text = "";
                        txtUserPassword.Password = "";
                        txtUserPasswordConfirm.Password = "";
                        txtUserFullName.Text = "";
                        await LoadUsersList();
                    }
                    else
                    {
                        string error = await response.Content.ReadAsStringAsync();
                        SetUserStatus($"❌ Ошибка: {error}", false);
                    }
                }
                
            }
            catch (Exception ex)
            {
                SetUserStatus($"❌ Ошибка: {ex.Message}", false);
            }
        }

        private async void BtnRefreshUsers_Click(object sender, RoutedEventArgs e)
        {
            await LoadUsersList();
        }

        private async Task LoadUsersList()
        {
            try
            {
                using (var httpClient = new HttpClient())
                {
                    httpClient.DefaultRequestHeaders.Add("apikey", SUPABASE_KEY);
                    httpClient.DefaultRequestHeaders.Add("Authorization", $"Bearer {SERVICE_ROLE_KEY}");

                    var response = await httpClient.GetAsync($"{SUPABASE_URL}/auth/v1/admin/users");
                    string content = await response.Content.ReadAsStringAsync();

                    dynamic result = JsonConvert.DeserializeObject(content);
                    var users = new List<UserItem>();

                    foreach (var user in result.users)
                    {
                        users.Add(new UserItem
                        {
                            Id = user.id,
                            Email = user.email,
                            CreatedAt = user.created_at
                        });
                    }

                    dgUsersList.ItemsSource = users;
                    SetUserStatus($"✅ Загружено {users.Count} пользователей", true);
                }
                
            }
            catch (Exception ex)
            {
                SetUserStatus($"❌ Ошибка загрузки: {ex.Message}", false);
            }
        }

        // ==================== ЭКСПОРТ ====================
        private void BtnRefresh_Click(object sender, RoutedEventArgs e)
        {
            LoadReports();
        }

        private void BtnExportCsv_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var dialog = CreateSaveFileDialog("CSV files (*.csv)|*.csv", "csv", "Отчет_по_дефектам");

                if (dialog.ShowDialog() == true)
                {
                    ExportToCsv(dialog.FileName);
                }
            }
            catch (Exception ex)
            {
                ShowError($"Ошибка экспорта: {ex.Message}");
            }
        }

        private void BtnExportExcel_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var dialog = CreateSaveFileDialog("Excel files (*.xlsx)|*.xlsx", "xlsx", "Отчет_по_дефектам");

                if (dialog.ShowDialog() == true)
                {
                    ExcelPackage.LicenseContext = LicenseContext.NonCommercial;
                    ExportToExcel(dialog.FileName);
                }
            }
            catch (Exception ex)
            {
                ShowError($"Ошибка экспорта: {ex.Message}");
            }
        }

        private void ExportToCsv(string filePath)
        {
            var items = dgSummaryReport.ItemsSource as List<SummaryReportItem>;

            if (items == null || !items.Any())
            {
                ShowMessage("Нет данных для экспорта", "Информация");
                return;
            }

            using (var writer = new StreamWriter(filePath, false, Encoding.UTF8))
            {
                writer.WriteLine("Дефект;Смена А;Смена Б;Смена В;Смена Г;Всего");
                foreach (var item in items)
                {
                    writer.WriteLine($"{item.DefectName};{item.ShiftA};{item.ShiftB};{item.ShiftV};{item.ShiftG};{item.Total}");
                }
            }

            ShowMessage($"Данные экспортированы в {filePath}", "Успех");
        }

        private void ExportToExcel(string filePath)
        {
            using (var package = new ExcelPackage())
            {
                CreateSummarySheet(package);
                CreateDetailSheet(package);
                CreateMonthlySheet(package);
                CreateInfoSheet(package);

                File.WriteAllBytes(filePath, package.GetAsByteArray());
            }

            ShowMessage($"Отчет экспортирован в Excel!\n{filePath}", "Успех");
        }

        private void CreateSummarySheet(ExcelPackage package)
        {
            var sheet = package.Workbook.Worksheets.Add("Сводный отчет");
            var items = dgSummaryReport.ItemsSource as List<SummaryReportItem>;

            if (items == null || !items.Any()) return;

            sheet.Cells[1, 1].Value = "Дефект";
            sheet.Cells[1, 2].Value = "Смена А";
            sheet.Cells[1, 3].Value = "Смена Б";
            sheet.Cells[1, 4].Value = "Смена В";
            sheet.Cells[1, 5].Value = "Смена Г";
            sheet.Cells[1, 6].Value = "Всего";

            FormatHeaderRow(sheet, 1, 6);

            int row = 2;
            foreach (var item in items)
            {
                sheet.Cells[row, 1].Value = item.DefectName;
                sheet.Cells[row, 2].Value = item.ShiftA;
                sheet.Cells[row, 3].Value = item.ShiftB;
                sheet.Cells[row, 4].Value = item.ShiftV;
                sheet.Cells[row, 5].Value = item.ShiftG;
                sheet.Cells[row, 6].Value = item.Total;
                row++;
            }

            sheet.Cells[1, 1, row - 1, 6].AutoFitColumns();
        }

        private void CreateDetailSheet(ExcelPackage package)
        {
            var sheet = package.Workbook.Worksheets.Add("Детализация");
            var items = dgShiftDetail.ItemsSource as List<ShiftDetailItem>;

            if (items == null || !items.Any()) return;

            sheet.Cells[1, 1].Value = "Дата";
            sheet.Cells[1, 2].Value = "Партия";
            sheet.Cells[1, 3].Value = "Дефект";
            sheet.Cells[1, 4].Value = "Количество";
            sheet.Cells[1, 5].Value = "Примечание";

            FormatHeaderRow(sheet, 1, 5);

            int row = 2;
            foreach (var item in items)
            {
                sheet.Cells[row, 1].Value = item.Date.ToString("dd.MM.yyyy HH:mm");
                sheet.Cells[row, 2].Value = item.BatchNumber;
                sheet.Cells[row, 3].Value = item.DefectName;
                sheet.Cells[row, 4].Value = item.DefectCount;
                sheet.Cells[row, 5].Value = item.Notes;
                row++;
            }

            sheet.Cells[1, 1, row - 1, 5].AutoFitColumns();
        }

        private void CreateMonthlySheet(ExcelPackage package)
        {
            var sheet = package.Workbook.Worksheets.Add("По месяцам");
            var items = dgMonthlyStats.ItemsSource as List<MonthlyStatItem>;

            if (items == null || !items.Any()) return;

            sheet.Cells[1, 1].Value = "Месяц";
            sheet.Cells[1, 2].Value = "Смена А";
            sheet.Cells[1, 3].Value = "Смена Б";
            sheet.Cells[1, 4].Value = "Смена В";
            sheet.Cells[1, 5].Value = "Смена Г";
            sheet.Cells[1, 6].Value = "Всего";

            FormatHeaderRow(sheet, 1, 6);

            int row = 2;
            foreach (var item in items)
            {
                sheet.Cells[row, 1].Value = item.Month;
                sheet.Cells[row, 2].Value = item.ShiftA;
                sheet.Cells[row, 3].Value = item.ShiftB;
                sheet.Cells[row, 4].Value = item.ShiftV;
                sheet.Cells[row, 5].Value = item.ShiftG;
                sheet.Cells[row, 6].Value = item.Total;
                row++;
            }

            sheet.Cells[1, 1, row - 1, 6].AutoFitColumns();
        }

        private void CreateInfoSheet(ExcelPackage package)
        {
            var sheet = package.Workbook.Worksheets.Add("Информация");

            sheet.Cells[1, 1].Value = "Отчет по дефектам фанеры";
            sheet.Cells[1, 1].Style.Font.Size = 16;
            sheet.Cells[1, 1].Style.Font.Bold = true;

            sheet.Cells[3, 1].Value = "Дата формирования:";
            sheet.Cells[3, 2].Value = DateTime.Now.ToString("dd.MM.yyyy HH:mm:ss");

            sheet.Cells[4, 1].Value = "Период:";
            sheet.Cells[4, 2].Value = $"{dpStartDate.SelectedDate:dd.MM.yyyy} - {dpEndDate.SelectedDate:dd.MM.yyyy}";

            sheet.Cells[5, 1].Value = "Пользователь:";
            sheet.Cells[5, 2].Value = _currentUser.Email;

            sheet.Column(1).Width = 20;
            sheet.Column(2).Width = 40;
        }

        private void FormatHeaderRow(ExcelWorksheet sheet, int row, int colCount)
        {
            using (var range = sheet.Cells[row, 1, row, colCount])
            {
                range.Style.Font.Bold = true;
                range.Style.Fill.PatternType = OfficeOpenXml.Style.ExcelFillStyle.Solid;
                range.Style.Fill.BackgroundColor.SetColor(System.Drawing.Color.LightGray);
            }
        }

        private Microsoft.Win32.SaveFileDialog CreateSaveFileDialog(string filter, string defaultExt, string fileName)
        {
            return new Microsoft.Win32.SaveFileDialog
            {
                Filter = filter,
                FilterIndex = 1,
                DefaultExt = defaultExt,
                FileName = $"{fileName}_{DateTime.Now:yyyyMMdd_HHmmss}"
            };
        }

        // ==================== ВСПОМОГАТЕЛЬНЫЕ МЕТОДЫ ====================
        private HttpClient CreateHttpClient()
        {
            var client = new HttpClient();
            client.DefaultRequestHeaders.Add("apikey", SUPABASE_KEY);
            client.DefaultRequestHeaders.Add("Authorization", $"Bearer {SUPABASE_KEY}");
            client.DefaultRequestHeaders.Add("Prefer", "return=representation");
            return client;
        }

        private async void BtnLogout_Click(object sender, RoutedEventArgs e)
        {
            var result = MessageBox.Show("Вы уверены, что хотите выйти?", "Подтверждение",
                MessageBoxButton.YesNo, MessageBoxImage.Question);

            if (result == MessageBoxResult.Yes)
            {
                await _supabase.Auth.SignOut();
                var loginWindow = new MainWindow();
                loginWindow.Show();
                Close();
            }
        }

        private void SetStatus(string message)
        {
            Dispatcher.Invoke(() => txtStatus.Text = message);
        }

        private void SetDefectStatus(string message, bool isSuccess)
        {
            Dispatcher.Invoke(() =>
            {
                txtDefectStatus.Text = message;
                txtDefectStatus.Foreground = isSuccess ? System.Windows.Media.Brushes.Green : System.Windows.Media.Brushes.Red;
            });
        }

        private void SetUserStatus(string message, bool isSuccess)
        {
            Dispatcher.Invoke(() =>
            {
                txtUserStatus.Text = message;
                txtUserStatus.Foreground = isSuccess ? System.Windows.Media.Brushes.Green : System.Windows.Media.Brushes.Red;
            });
        }

        private void ShowError(string message)
        {
            Dispatcher.Invoke(() => MessageBox.Show(message, "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error));
        }

        private void ShowWarning(string message)
        {
            Dispatcher.Invoke(() => MessageBox.Show(message, "Внимание", MessageBoxButton.OK, MessageBoxImage.Warning));
        }

        private void ShowMessage(string message, string title)
        {
            Dispatcher.Invoke(() => MessageBox.Show(message, title, MessageBoxButton.OK, MessageBoxImage.Information));
        }

        private string FormatDate(DateTime date) => date.ToString("dd.MM.yyyy");
        private string FormatMonth(DateTime date) => date.ToString("MMMM yyyy", new System.Globalization.CultureInfo("ru-RU"));

        // ==================== КЛАССЫ ДЛЯ ДАННЫХ ====================
        public class DefectItem
        {
            public int Id { get; set; }
            public string Code { get; set; }
            public string Name { get; set; }
            public string Category { get; set; }
            public int SortOrder { get; set; }
        }

        public class UserItem
        {
            public string Id { get; set; }
            public string Email { get; set; }
            public DateTime CreatedAt { get; set; }
        }
    }
}