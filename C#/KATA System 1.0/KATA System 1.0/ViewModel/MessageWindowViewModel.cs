using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KATASystem_1_0.Coer.Models;
using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace KATASystem_1_0.ViewModel
{
    public class MessageWindowViewModel : ObservableObject
    {
        public MessageModel Model { get; }

        public DialogResult Result { get; private set; } = DialogResult.None;

        /// <summary>
        /// إجراء إغلاق النافذة يتم ربطه من الطبقة المستضيفة دون اقتران مباشر بالواجهة
        /// </summary>
        public Action? CloseWindowAction { get; set; }

        // خصائص العرض الديناميكية
        public bool HasDetails => !string.IsNullOrWhiteSpace(Model.Details);

        public string PrimaryButtonText { get; private set; } = string.Empty;
        public bool HasPrimaryButton => !string.IsNullOrWhiteSpace(PrimaryButtonText);

        public string SecondaryButtonText { get; private set; } = string.Empty;
        public bool HasSecondaryButton => !string.IsNullOrWhiteSpace(SecondaryButtonText);

        public string TertiaryButtonText { get; private set; } = string.Empty;
        public bool HasTertiaryButton => !string.IsNullOrWhiteSpace(TertiaryButtonText);

        private DialogResult _primaryResult = DialogResult.OK;
        private DialogResult _secondaryResult = DialogResult.Cancel;
        private DialogResult _tertiaryResult = DialogResult.None;
        private DialogResult _dismissResult = DialogResult.Cancel;

        private Brush _toneBrush = Brushes.DodgerBlue;
        public Brush ToneBrush
        {
            get => _toneBrush;
            private set => SetProperty(ref _toneBrush, value);
        }

        // الأوامر
        public ICommand PrimaryCommand { get; }
        public ICommand SecondaryCommand { get; }
        public ICommand TertiaryCommand { get; }
        public ICommand DismissCommand { get; }
        public ICommand EnterCommand { get; }

        public MessageWindowViewModel(MessageModel model)
        {
            Model = model ?? throw new ArgumentNullException(nameof(model));

            ConfigureButtons();
            RefreshThemeBrush();

            PrimaryCommand = new RelayCommand(() => CompleteWithResult(_primaryResult));
            SecondaryCommand = new RelayCommand(() => CompleteWithResult(_secondaryResult));
            TertiaryCommand = new RelayCommand(() => CompleteWithResult(_tertiaryResult));
            DismissCommand = new RelayCommand(() => CompleteWithResult(_dismissResult));
            EnterCommand = new RelayCommand(() => CompleteWithResult(_primaryResult));
        }

        public void RefreshThemeBrush()
        {
            string resourceKey = Model.Type switch
            {
                MessageType.Success => "SuccessBrush",
                MessageType.Error => "DangerBrush",
                MessageType.Warning => "AccentBrush",
                MessageType.Question => "PrimaryBrush",
                _ => "PrimaryBrush"
            };

            if (Application.Current?.TryFindResource(resourceKey) is Brush themeBrush)
            {
                ToneBrush = themeBrush;
            }
        }

        private void ConfigureButtons()
        {
            switch (Model.Buttons)
            {
                case MessageBoxButtons.OK:
                    PrimaryButtonText = Model.OkButtonText;
                    _primaryResult = DialogResult.OK;
                    _dismissResult = DialogResult.OK;
                    break;

                case MessageBoxButtons.OKCancel:
                    PrimaryButtonText = Model.OkButtonText;
                    _primaryResult = DialogResult.OK;

                    SecondaryButtonText = Model.CancelButtonText;
                    _secondaryResult = DialogResult.Cancel;

                    _dismissResult = DialogResult.Cancel;
                    break;

                case MessageBoxButtons.YesNo:
                    PrimaryButtonText = Model.YesButtonText;
                    _primaryResult = DialogResult.Yes;

                    SecondaryButtonText = Model.NoButtonText;
                    _secondaryResult = DialogResult.No;

                    _dismissResult = DialogResult.Cancel;
                    break;

                case MessageBoxButtons.YesNoCancel:
                    PrimaryButtonText = Model.YesButtonText;
                    _primaryResult = DialogResult.Yes;

                    SecondaryButtonText = Model.NoButtonText;
                    _secondaryResult = DialogResult.No;

                    TertiaryButtonText = Model.CancelButtonText;
                    _tertiaryResult = DialogResult.Cancel;

                    _dismissResult = DialogResult.Cancel;
                    break;

                case MessageBoxButtons.RetryCancel:
                    PrimaryButtonText = Model.RetryButtonText;
                    _primaryResult = DialogResult.Retry;

                    SecondaryButtonText = Model.CancelButtonText;
                    _secondaryResult = DialogResult.Cancel;

                    _dismissResult = DialogResult.Cancel;
                    break;

                case MessageBoxButtons.AbortRetryIgnore:
                    PrimaryButtonText = Model.AbortButtonText;
                    _primaryResult = DialogResult.Abort;

                    SecondaryButtonText = Model.RetryButtonText;
                    _secondaryResult = DialogResult.Retry;

                    TertiaryButtonText = Model.IgnoreButtonText;
                    _tertiaryResult = DialogResult.Ignore;

                    _dismissResult = DialogResult.Cancel;
                    break;
            }
        }

        private void CompleteWithResult(DialogResult result)
        {
            Result = result;
            CloseWindowAction?.Invoke();
        }
    }
}