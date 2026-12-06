namespace KATASystem_1_0.ViewModel
{
    public class ToolbarMessage
    {
        public bool IsVisible { get; }
        public object? TargetViewModel { get; }
        // الشاشة التي أرسلت الرسالة. إن وُجدت تُعالَج الرسالة في النافذة التي تعرض هذه الشاشة بالذات (لا في "النافذة النشطة" الثابتة)
        public object? Source { get; init; }

        public ToolbarMessage(bool isVisible, object? targetViewModel)
        {
            IsVisible = isVisible;
            TargetViewModel = targetViewModel;
        }
    }
}