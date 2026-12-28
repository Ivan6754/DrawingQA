using HostMgd.ApplicationServices;
using HostMgd.EditorInput;
using Teigha.Colors;
using Teigha.DatabaseServices;
using Teigha.Geometry;

namespace DrawingQA;

public static class PdfExporter
{
    private const double MarginFraction = 0.28;

    private static readonly string[] PdfPrinterNames =
    {
        "Встроенный PDF-принтер",
        "Built-in PDF Printer",
        "DWG To PDF.pc3"
    };

    public static string? ExportActiveDocument(Document doc)
    {
        var ed = doc.Editor;

        var defaultPath = OutputPathHelper.Resolve(doc, "FlatPlan", ".pdf");
        var opts = new PromptSaveFileOptions("\nСохранить PDF как")
        {
            DialogCaption = "SAVEPDF — сохранить план в PDF",
            Filter = "PDF (*.pdf)|*.pdf",
            InitialDirectory = Path.GetDirectoryName(defaultPath) ??
                               Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
            InitialFileName = Path.GetFileName(defaultPath),
            PreferCommandLine = false,
            DeriveInitialFilenameFromDrawingName = false
        };

        var res = ed.GetFileNameForSave(opts);
        if (res.Status != PromptStatus.OK)
            return null;

        var path = res.StringResult;
        if (!path.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase))
            path += ".pdf";

        ExportToFile(doc, path);
        return path;
    }

    public static void ExportToFile(Document doc, string pdfPath)
    {
        if (string.IsNullOrWhiteSpace(pdfPath))
            throw new ArgumentException("Не указан путь PDF.", nameof(pdfPath));

        var dir = Path.GetDirectoryName(pdfPath);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);

        var marginIds = AddInvisibleMarginMarkers(doc.Database);
        try
        {
            PlotNow(doc, pdfPath, dir);
        }
        finally
        {
            EraseEntities(doc.Database, marginIds);
        }

        if (File.Exists(pdfPath))
            return;

        var stem = Path.GetFileNameWithoutExtension(pdfPath);
        var alt = Directory.Exists(dir)
            ? Directory.GetFiles(dir!, stem + "*.pdf")
                .OrderByDescending(File.GetLastWriteTimeUtc)
                .FirstOrDefault()
            : null;

        if (alt == null)
            throw new InvalidOperationException(
                "Печать завершилась без файла PDF. Проверьте принтер «Встроенный PDF-принтер».");
    }

    private static void PlotNow(Document doc, string pdfPath, string? dir)
    {
        doc.Database.UpdateExt(true);

        dynamic comDoc = doc.AcadDocument
            ?? throw new InvalidOperationException("Не удалось получить COM-документ nanoCAD.");
        dynamic layout = comDoc.ActiveLayout
            ?? throw new InvalidOperationException("Не удалось получить активный лист.");
        dynamic plot = comDoc.Plot
            ?? throw new InvalidOperationException("Не удалось получить объект печати.");

        try { layout.RefreshPlotDeviceInfo(); }
        catch {  }

        SetPdfPrinter(layout);

        try { layout.CenterPlot = true; } catch { }
        try { layout.PlotWithLineweights = true; } catch { }
        try { layout.UseStandardScale = true; } catch { }
        try { layout.StandardScale = 0; } catch {  }
        try { layout.PlotType = 1; } catch {  }

        try { layout.PlotRotation = 1; } catch {  }
        foreach (var media in new[]
                 {
                     "ISO A4 (297.00 x 210.00 MM)",
                     "A4",
                     "ISO A4",
                     "ISO_A4"
                 })
        {
            try { layout.CanonicalMediaName = media; break; }
            catch {  }
        }

        try
        {
            dynamic custom = plot.CustomPlotSettings[layout];
            custom.UseDWGPath = false;
            custom.FileFolder = dir ?? "";
            custom.UsePrefinedNames = true;
            custom.FileMask = Path.GetFileNameWithoutExtension(pdfPath);
            custom.PlotToFile = true;
            custom.RunPDFApp = false;
            custom.IfFileExist = 1;
            try { custom.PaperOutMargins = 1; } catch { }
            try { custom.Alignment = 3; } catch { }
            try { custom.InflateWidth = 0; } catch { }
            plot.CustomPlotSettings[layout] = custom;
        }
        catch
        {
            
        }

        plot.PlotToFile(pdfPath);
    }

    
    private static List<ObjectId> AddInvisibleMarginMarkers(Database db)
    {
        db.UpdateExt(true);
        var min = db.Extmin;
        var max = db.Extmax;

        double w = Math.Max(1.0, max.X - min.X);
        double h = Math.Max(1.0, max.Y - min.Y);
        double padX = w * MarginFraction;
        double padY = h * MarginFraction;

        var corners = new[]
        {
            new Point3d(min.X - padX, min.Y - padY, 0),
            new Point3d(max.X + padX, min.Y - padY, 0),
            new Point3d(max.X + padX, max.Y + padY, 0),
            new Point3d(min.X - padX, max.Y + padY, 0)
        };

        var ids = new List<ObjectId>(4);
        using var tr = db.TransactionManager.StartTransaction();
        var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
        var ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForWrite);

        foreach (var p in corners)
        {
            var pt = new DBPoint(p)
            {
                Layer = "0",
                Color = Color.FromColorIndex(ColorMethod.ByAci, 7)
            };
            var id = ms.AppendEntity(pt);
            tr.AddNewlyCreatedDBObject(pt, true);
            ids.Add(id);
        }

        tr.Commit();
        db.UpdateExt(true);
        return ids;
    }

    private static void EraseEntities(Database db, List<ObjectId> ids)
    {
        if (ids.Count == 0) return;

        using var tr = db.TransactionManager.StartTransaction();
        foreach (var id in ids)
        {
            if (id.IsNull || id.IsErased) continue;
            try
            {
                var ent = (Entity)tr.GetObject(id, OpenMode.ForWrite);
                ent.Erase();
            }
            catch
            {
                
            }
        }

        tr.Commit();
        try { db.UpdateExt(true); } catch {  }
    }

    private static void SetPdfPrinter(dynamic layout)
    {
        Exception? last = null;
        foreach (var name in PdfPrinterNames)
        {
            try
            {
                layout.ConfigName = name;
                return;
            }
            catch (Exception ex)
            {
                last = ex;
            }
        }

        throw new InvalidOperationException(
            "Не найден встроенный PDF-принтер nanoCAD.", last);
    }
}
