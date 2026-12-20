using System;
using System.IO;
using Microsoft.Win32;
using static EasyVibrance.Locale;

namespace EasyVibrance
{
    internal sealed partial class Dashboard
    {
        // Let Explorer remember the last location and expose This PC, mapped drives and search.
        internal static FileDialog CreatePicker(string extension, string suggested)
        {
            bool executable = extension == ".exe";
            FileDialog dialog = suggested == null
                ? (FileDialog)new OpenFileDialog { CheckFileExists=true, Multiselect=false }
                : new SaveFileDialog { FileName=suggested+extension, OverwritePrompt=true };
            dialog.Title = T(executable ? "Browse" : suggested == null ? "OpenFile" : "SaveFile");
            dialog.Filter = T(executable ? "Exe" : "PresetFile")+" (*"+extension+")|*"+extension;
            dialog.DefaultExt = extension;
            dialog.AddExtension = true;
            dialog.CheckPathExists = true;
            dialog.RestoreDirectory = true;
            return dialog;
        }

        internal void PickFile(string extension, string suggested, Action<string> selected)
        {
            var dialog = CreatePicker(extension, suggested);
            if (dialog.ShowDialog(Window) != true || disposed) return;
            // Explorer's filter does not constrain a manually typed file name.
            if (!String.Equals(Path.GetExtension(dialog.FileName), extension, StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException(T("BadFile")+"  "+extension);
            selected(dialog.FileName);
        }
    }
}
