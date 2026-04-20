using System;

namespace desktopKrasniyYakor.Models
{
    // Модель для сводного отчета
    public class SummaryReportItem
    {
        public string DefectName { get; set; }
        public int ShiftA { get; set; }
        public int ShiftB { get; set; }
        public int ShiftV { get; set; }
        public int ShiftG { get; set; }
        public int Total => ShiftA + ShiftB + ShiftV + ShiftG;
    }

    // Модель для детализации по сменам
    public class ShiftDetailItem
    {
        public DateTime Date { get; set; }
        public string BatchNumber { get; set; }
        public string DefectName { get; set; }
        public int DefectCount { get; set; }
        public string Notes { get; set; }
    }

    // Модель для статистики по месяцам
    public class MonthlyStatItem
    {
        public string Month { get; set; }
        public int ShiftA { get; set; }
        public int ShiftB { get; set; }
        public int ShiftV { get; set; }
        public int ShiftG { get; set; }
        public int Total => ShiftA + ShiftB + ShiftV + ShiftG;
    }

    // Модель для топ дефектов
    public class TopDefectItem
    {
        public int Rank { get; set; }
        public string DefectName { get; set; }
        public int TotalCount { get; set; }
        public double Percentage { get; set; }
    }
}