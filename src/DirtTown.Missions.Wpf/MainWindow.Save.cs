using System;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Editor.Core.Serialization;
using Microsoft.Win32;

namespace Editor.App;

public partial class MainWindow
{
    private bool _saveUiReady, _openingMap, _savingMap;
    private bool _dirty;
    private string? _baseWindowTitle;
    private Brush? _normalMapInfoBrush;
    private static readonly Brush UnsavedMapInfoBrush = new SolidColorBrush(Color.FromRgb(229, 179, 67));

    // All existing property, structure and transform code uses this member.
    // Keeping it as a property also updates the title on Esc/rollback.
    private bool _propertiesDirty
    {
        get => _dirty;
        set { _dirty = value; UpdateDocumentTitle(); }
    }

    private void InitializeSaveUi()
    {
        if (_saveUiReady) return;
        _saveUiReady = true;
        _baseWindowTitle = Title;
        _normalMapInfoBrush = MapInfo.Foreground;
        PreviewKeyDown += SaveKeyDown;
        PreviewKeyDown += HistoryKeyDown;

        UpdateDocumentTitle();
    }

    private void UpdateDocumentTitle()
    {
        if (!_saveUiReady) return;
        string name = _baseWindowTitle ?? "DirtTown Mission Editor";
        Title = _document == null ? name : $"{(_propertiesDirty ? "* " : "")}{(_projectMode ? _document.Name : Path.GetFileName(_document.FilePath))} — {name}";
        MapInfo.SetCurrentValue(TextBlock.ForegroundProperty,
            _document != null && _propertiesDirty ? UnsavedMapInfoBrush : _normalMapInfoBrush);
    }

    private void SaveKeyDown(object sender, KeyEventArgs e)
    {
        if (_projectMode || e.Handled || e.Key != Key.S) return;
        var mods = Keyboard.Modifiers;
        if (mods != ModifierKeys.Control && mods != (ModifierKeys.Control | ModifierKeys.Shift)) return;
        e.Handled = true;
        SaveDocument(mods.HasFlag(ModifierKeys.Shift));
    }

    private void SaveToml_Click(object sender, RoutedEventArgs e) => SaveDocument(false);
    private void SaveAsToml_Click(object sender, RoutedEventArgs e) => SaveDocument(true);

    public bool HasPendingProjectChanges => _propertiesDirty || _roadFirst!=null || MapCanvas.IsMouseCaptured || PropertiesHost.Children.OfType<TextBox>().Any(t=>t.ReadLocalValue(Control.BorderBrushProperty) is SolidColorBrush b && b.Color==Colors.IndianRed);
    public bool CanLeave() => !_openingMap && !_savingMap && ConfirmSaveChanges();
    public bool ApplyProjectChanges()
    {
        if(!_projectMode||_openingMap||_savingMap)return false;
        CommitActiveTransform();
        if(_roadFirst!=null || PropertiesHost.Children.OfType<TextBox>().Any(t=>t.ReadLocalValue(Control.BorderBrushProperty) is SolidColorBrush b && b.Color==Colors.IndianRed)) return SaveDocument(false);
        return !_propertiesDirty || SaveDocument(false);
    }
    public bool TryAutosaveProjectChanges()
    {
        if(!_projectMode||_openingMap||_savingMap||_roadFirst!=null||MapCanvas.IsMouseCaptured)return false;
        if(PropertiesHost.Children.OfType<TextBox>().Any(t=>t.ReadLocalValue(Control.BorderBrushProperty) is SolidColorBrush b && b.Color==Colors.IndianRed))return false;
        return !_propertiesDirty || SaveDocument(false,true);
    }
    public bool SaveCurrent(bool saveAs=false) => SaveDocument(saveAs);

    // Commit a drag that has already changed the model. An incomplete two-click
    // road is only a preview, not part of the persisted mission data.
    private void CommitActiveTransform()
    {
        FinishTransform(false);
        FinishRoadDrag(false);
        _panStart = null;
        if (MapCanvas.IsMouseCaptured) MapCanvas.ReleaseMouseCapture();
    }

    private bool ConfirmSaveChanges()
    {
        if (_document == null) return true;
        CommitActiveTransform();
        if (!_propertiesDirty) return true;
        var answer = ShowSaveDialog(
            _projectMode ? "Apply mission changes to the project before closing?" : $"Save changes to {Path.GetFileName(_document.FilePath)} before continuing?",
            "Unsaved changes", MessageBoxButton.YesNoCancel, MessageBoxImage.Question);
        return answer switch
        {
            MessageBoxResult.Yes => SaveDocument(false),
            MessageBoxResult.No => true,
            _ => false
        };
    }

    private bool SaveDocument(bool saveAs, bool quiet=false)
    {
        InitializeSaveUi();
        if (_openingMap || _savingMap) return false;
        if (_document == null)
        {
            StatusText.Text = "Open a TOML map before saving.";
            return false;
        }
        CommitActiveTransform();
        if (_roadFirst != null)
        {
            ShowSaveDialog( "Finish the current road or press Esc before saving.", "Save map",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return false;
        }
        if (PropertiesHost.Children.OfType<TextBox>().Any(t => t.ReadLocalValue(Control.BorderBrushProperty) is SolidColorBrush b && b.Color == Colors.IndianRed))
        {
            ShowSaveDialog( "Correct the highlighted invalid value, or reselect the object to restore its last valid value.",
                "Save map", MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }
        var doc = _document;
        string destination = doc.FilePath;
        if (_projectMode && saveAs) { StatusText.Text = "Use the global project Save As command."; return false; }
        if (saveAs)
        {
            var dialog = new SaveFileDialog
            {
                Title = "Save map as", Filter = "TOML maps (*.toml)|*.toml", DefaultExt = ".toml",
                AddExtension = true, OverwritePrompt = true,
                InitialDirectory = Path.GetDirectoryName(Path.GetFullPath(doc.FilePath)),
                FileName = Path.GetFileNameWithoutExtension(doc.FilePath) + "_missions.toml"
            };
            if (dialog.ShowDialog(Host) != true) return false;
            destination = dialog.FileName;
        }

        _savingMap = true;
        try
        {
            var result = TomlMissionWriter.Save(doc, destination, allowOverwrite: saveAs);
            if (_projectMode) { ProjectApplied?.Invoke(); ProjectSaved = true; }
            _history.MarkSaved(doc);
            _propertiesDirty = false;
            UpdateHistoryButtons();
            MapInfo.Text = $"{doc.Name} | {doc.MapSize:G} × {doc.MapSize:G} m";
            StatusText.Text = $"{(_projectMode ? "Applied to project session" : result.Written ? "Saved" : "No changes")} | {result.Missions} missions | {result.Tasks} tasks | {result.PreservedMapOperations} map operations preserved";
            if (!_projectMode) RememberMap(result.Path);
            StatusText.ToolTip = $"{result.Mode}\n{result.Path}" + (result.BackupPath == null ? "" : "\nBackup: " + result.BackupPath);
            return true;
        }
        catch (Exception ex)
        {
            StatusText.Text = "Save failed — check the error before retrying.";
            if(!quiet) ShowSaveDialog( ex.Message, "Save TOML failed", MessageBoxButton.OK, MessageBoxImage.Error);
            return false;
        }
        finally { _savingMap = false; }
    }
}
