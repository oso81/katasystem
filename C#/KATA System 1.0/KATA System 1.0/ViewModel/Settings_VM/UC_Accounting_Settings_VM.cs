using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KATASystem_1_0.Core.Models;
using KATASystem_1_0.Core.Services;
using KATASystem_1_0.Views.Services;

namespace KATASystem_1_0.ViewModel.Settings_VM
{
    /// <summary>صف فترة مالية: تبديل «مغلق» ينفذ الإقفال/الفتح فعلياً عبر الخدمة ويرجع التبديل عند الرفض.</summary>
    public partial class FiscalPeriodRow : ObservableObject
    {
        private readonly Func<FiscalPeriodRow, bool, Task<bool>> _apply;
        private bool _closed, _busy;
        public int Id { get; }
        public string MonthName { get; }
        public int Year { get; }
        public FiscalPeriodRow(FiscalPeriod p, Func<FiscalPeriodRow, bool, Task<bool>> apply)
        {
            Id = p.Id; Year = p.StartDate.Year; MonthName = JournalMonthName(p.StartDate.Month); _closed = p.IsClosed; _apply = apply;
        }
        private static string JournalMonthName(int m) => new[] { "كانون الثاني", "شباط", "آذار", "نيسان", "أيار", "حزيران", "تموز", "آب", "أيلول", "تشرين الأول", "تشرين الثاني", "كانون الأول" }[m - 1];
        public bool IsClosed
        {
            get => _closed;
            set
            {
                if (_closed == value || _busy) return;
                _ = ChangeAsync(value);
            }
        }
        private async Task ChangeAsync(bool value)
        {
            _busy = true;
            bool ok = await _apply(this, value);
            _busy = false;
            _closed = ok ? value : _closed;
            OnPropertyChanged(nameof(IsClosed));   // عند الفشل يعود العرض للقيمة الفعلية
        }
    }

    /// <summary>إعدادات المحاسبة: المفعّل فعلياً هو الفترات المالية (إنشاء سنة، إقفال/فتح شهر). بقية الخيارات للعرض فقط حالياً.</summary>
    public partial class UC_Accounting_Settings_VM : ObservableObject
    {
        private readonly IJournalService _svc;
        private readonly IMessageService _msg;

        public UC_Accounting_Settings_VM(IJournalService svc, IMessageService msg)
        {
            _svc = svc; _msg = msg;
            _fiscalYearStart = new DateTime(DateTime.Today.Year, 1, 1);
            _fiscalYearEnd = new DateTime(DateTime.Today.Year, 12, 31);
            GenerateFiscalPeriodsCommand = new AsyncRelayCommand(GenerateAsync);
            SaveAccountingSettingsCommand = new RelayCommand(() => { });
            _ = LoadAsync();
        }

        public ObservableCollection<FiscalPeriodRow> FiscalPeriods { get; } = new();
        public IAsyncRelayCommand GenerateFiscalPeriodsCommand { get; }
        public IRelayCommand SaveAccountingSettingsCommand { get; }

        [ObservableProperty] private DateTime? _fiscalYearStart;
        [ObservableProperty] private DateTime? _fiscalYearEnd;

        partial void OnFiscalYearStartChanged(DateTime? value)
        {
            if (value.HasValue) FiscalYearEnd = new DateTime(value.Value.Year, 12, 31);   // السنة المالية = سنة ميلادية كاملة
        }

        private async Task LoadAsync()
        {
            try
            {
                var list = await _svc.GetPeriodsAsync();
                FiscalPeriods.Clear();
                foreach (var p in list.OrderByDescending(x => x.StartDate)) FiscalPeriods.Add(new FiscalPeriodRow(p, ApplyAsync));
            }
            catch (ValidationException ex) { _msg.Show(ex.Message, "الفترات المالية", MessageType.Warning); }
            catch (Exception ex) { _msg.Show("تعذر تحميل الفترات المالية.", "الفترات المالية", MessageType.Error, details: ex.GetBaseException().Message); }
        }

        private async Task<bool> ApplyAsync(FiscalPeriodRow row, bool closed)
        {
            try { await _svc.SetPeriodClosedAsync(row.Id, closed); return true; }
            catch (ValidationException ex) { _msg.Show(ex.Message, "الفترات المالية", MessageType.Warning); return false; }
            catch (Exception ex) { _msg.Show("تعذر تنفيذ العملية.", "الفترات المالية", MessageType.Error, details: ex.GetBaseException().Message); return false; }
        }

        private async Task GenerateAsync()
        {
            if (!FiscalYearStart.HasValue) { _msg.Show("اختر تاريخ بداية السنة.", "الفترات المالية", MessageType.Warning); return; }
            int year = FiscalYearStart.Value.Year;
            try
            {
                bool created = await _svc.CreateYearAsync(year);
                _msg.Show(created ? $"تم إنشاء فترات سنة {year} (12 شهراً)." : $"فترات سنة {year} موجودة مسبقاً.", "الفترات المالية", created ? MessageType.Success : MessageType.Information);
                await LoadAsync();
            }
            catch (ValidationException ex) { _msg.Show(ex.Message, "الفترات المالية", MessageType.Warning); }
            catch (Exception ex) { _msg.Show("تعذر إنشاء الفترات.", "الفترات المالية", MessageType.Error, details: ex.GetBaseException().Message); }
        }
    }
}
