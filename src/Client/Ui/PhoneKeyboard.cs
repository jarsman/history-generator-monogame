using Microsoft.Xna.Framework.Input;
using Microsoft.Xna.Framework.Input.Touch;
using Myra.Graphics2D.UI;

namespace Client.Ui;

/// <summary>Opens the keyboard of the phone when a finger touches a text box, which a text box of Myra does not.</summary>
public static class PhoneKeyboard
{
    /// <param name="title">What to write, for the window of the keyboard.</param>
    public static TextBox WithPhoneKeyboard(this TextBox box, Func<string> title)
    {
        box.TouchDown += (_, _) => Ask(box, title());
        return box;
    }

    private static async void Ask(TextBox box, string title)
    {
        if (TouchPanel.GetState().Count > 0 && !KeyboardInput.IsVisible
            && await KeyboardInput.Show(title, "", box.Text ?? "") is { } text)
        {
            box.Text = text.Trim();
        }
    }
}
