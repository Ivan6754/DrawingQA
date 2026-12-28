using HostMgd.ApplicationServices;
using HostMgd.EditorInput;
using Teigha.Runtime;

namespace DrawingQA;

public class Commands
{
    [CommandMethod("FLATPLAN")]
    public void GenerateFlatPlan()
    {
        var doc = Application.DocumentManager.MdiActiveDocument;
        if (doc == null)
            return;

        var ed = doc.Editor;
        ed.WriteMessage("\nFLATPLAN: план квартиры");

        try
        {
            var prompt = new PromptDoubleOptions(
                $"\nПлощадь квартиры, м² [{FlatPlanGenerator.MinAreaM2}..{FlatPlanGenerator.MaxAreaM2}]")
            {
                AllowNegative = false,
                AllowZero = false,
                DefaultValue = FlatPlanGenerator.DefaultAreaM2,
                UseDefaultValue = true
            };

            var res = ed.GetDouble(prompt);

            if (res.Status != PromptStatus.OK)
            {
                ed.WriteMessage("\nОперация отменена.");
                return;
            }

            var result = FlatPlanGenerator.Draw(doc.Database, res.Value);

            ed.WriteMessage($"\nГотово. Общая площадь: {result.TotalAreaM2:0.0} м²");
            ed.WriteMessage(
                $"\n  1. Жилая комната: {result.LivingM2:0.0} м²" +
                $" | 1а. Балкон: {result.BalconyM2:0.0} м²");

            ed.WriteMessage(
                $"\n  2. Кухня: {result.KitchenM2:0.0} м²" +
                $" | 3. Санузел: {result.BathM2:0.0} м²");

            ed.WriteMessage(
                $"\n  4. Коридор: {result.CorridorM2:0.0} м²");

            ed.WriteMessage("\nЕдиницы измерения: мм.");
            ed.WriteMessage("\nДля экспорта чертежа в PDF используйте SAVEPDF.");
            ed.WriteMessage("\nFLATPLAN: готово");
        }
        catch (System.Exception ex)
        {
            ed.WriteMessage($"\nFLATPLAN: ошибка — {ex.Message}");
        }
    }

    [CommandMethod("SAVEPDF")]
    public void SavePdf()
    {
        var doc = Application.DocumentManager.MdiActiveDocument;
        if (doc == null)
            return;

        var ed = doc.Editor;
        ed.WriteMessage("\nSAVEPDF: экспорт в PDF");

        try
        {
            var path = PdfExporter.ExportActiveDocument(doc);

            if (path == null)
            {
                ed.WriteMessage("\nЭкспорт отменён.");
                return;
            }

            ed.WriteMessage($"\nPDF успешно сохранён: {path}");
            ed.WriteMessage("\nSAVEPDF: готово ");
        }
        catch (System.Exception ex)
        {
            ed.WriteMessage($"\nSAVEPDF: ошибка — {ex.Message}");
        }
    }
}
