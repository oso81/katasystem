using KATASystem_1_0.Coer.Models;

namespace KATASystem_1_0.Views.Services
{
    public interface IMessageService
    {
        DialogResult Show(MessageModel model);

        DialogResult Show(
            string message,
            string title,
            MessageType type = MessageType.Information,
            MessageBoxButtons buttons = MessageBoxButtons.OK,
            string? details = null);
    }
}