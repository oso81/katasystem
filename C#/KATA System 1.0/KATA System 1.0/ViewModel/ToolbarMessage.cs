namespace KATASystem_1_0.ViewModel
{
    public class ToolbarMessage
    {
        public bool IsVisible { get; }
        public object? TargetViewModel { get; }

        public ToolbarMessage(bool isVisible, object? targetViewModel)
        {
            IsVisible = isVisible;
            TargetViewModel = targetViewModel;
        }
    }
}