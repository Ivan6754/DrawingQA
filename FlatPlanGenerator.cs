using Teigha.DatabaseServices;
using Teigha.Geometry;
using FontDescriptor = Teigha.GraphicsInterface.FontDescriptor;
using Polyline = Teigha.DatabaseServices.Polyline;

namespace DrawingQA;

public static class FlatPlanGenerator
{
    public const double MinAreaM2 = 28;
    public const double MaxAreaM2 = 55;
    public const double DefaultAreaM2 = 40;

    private static readonly System.Globalization.CultureInfo Ru =
        System.Globalization.CultureInfo.GetCultureInfo("ru-RU");

    private const double RefLiveW = 3.10;
    private const double RefLiveD = 6.40;   
    private const double RefLeftW = 2.90;
    private const double RefKitD = 2.90;    
    private const double RefBathW = 1.70;
    private const double RefBathD = 2.20;   
    private const double RefBalDepth = 0.85;
    private const double RefBalWidth = 2.70; 

    private const double WallBearingM = 0.38;
    private const double WallPartitionM = 0.10;
    private const double DoorM = 0.70;
    private const double DoorEntryM = 0.90;
    private const double WindowM = 1.40;

    private static double AreaM2FromMm(double widthMm, double heightMm) =>
        widthMm * heightMm / 1_000_000.0;

    public static FlatPlanResult Draw(Database db, double areaM2)
    {
        if (areaM2 < MinAreaM2 || areaM2 > MaxAreaM2)
            throw new ArgumentOutOfRangeException(nameof(areaM2),
                $"Площадь должна быть от {MinAreaM2} до {MaxAreaM2} м².");

        double refLiving = RefLiveW * RefLiveD;
        double refKitchen = RefLeftW * RefKitD;
        double refBath = RefBathW * RefBathD;
        double refCorTop = RefLiveD - RefKitD - RefBathD;
        double refCorridor = RefLeftW * refCorTop + (RefLeftW - RefBathW) * RefBathD;
        double refApt = refLiving + refKitchen + refBath + refCorridor;

        var k = Math.Sqrt(areaM2 / refApt);
        double Mm(double meters) => meters * 1000.0 * k;

        double tB = Mm(WallBearingM);
        double tP = Mm(WallPartitionM);
        double door = Mm(DoorM);
        double doorE = Mm(DoorEntryM);
        double win = Mm(WindowM);
        double balD = Mm(RefBalDepth);

        double liveW = Mm(RefLiveW);
        double liveD = Mm(RefLiveD);
        double leftW = Mm(RefLeftW);
        double kitD = Mm(RefKitD);
        double bathW = Mm(RefBathW);
        double bathD = Mm(RefBathD);
        double corTop = liveD - kitD - bathD;
        double balW = Mm(RefBalWidth);

        double xL = tB / 2;
        double xR = tB + leftW + liveW + tB / 2;
        double yB = tB / 2;
        double yT = tB + liveD + tB / 2;

        double x0 = tB;
        double y0 = tB;
        double xLive = x0 + leftW;
        double x1 = xLive + liveW;
        double yKit = y0 + kitD;
        double yBath = yKit + bathD;
        double y1 = y0 + liveD;
        double xBath = x0 + bathW;

        double balMid = (xLive + x1) / 2;
        double balX0 = balMid - balW / 2;
        double balX1 = balMid + balW / 2;
        double balY0 = -balD;
        double balDoorR = balX1 - Mm(0.25);
        double balDoorL = balDoorR - door;

        foreach (var layer in new[] { "Стены", "Перегородки", "Окна", "Двери", "Размеры", "Текст", "Таблица" })
            EnsureLayer(db, layer);
        var textStyleId = EnsureTimesNewRoman(db);

        using var tr = db.TransactionManager.StartTransaction();
        var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
        var ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForWrite);

        double hw = tB / 2;

        double kitWinL = x0 + (leftW - win) * 0.50;
        double kitWinR = kitWinL + win;
        double liveWinR = balDoorL - Mm(0.12);
        double liveWinL = liveWinR - win;
        if (liveWinL < balX0 + Mm(0.15))
        {
            liveWinL = balX0 + Mm(0.15);
            liveWinR = liveWinL + win;
            if (liveWinR > balDoorL - Mm(0.08))
                liveWinR = balDoorL - Mm(0.08);
        }

        AddBearingWall(ms, tr, xL - hw, yB, kitWinL, yB, tB);
        AddWindow(ms, tr, kitWinL, yB, kitWinR, yB, tB);
        AddBearingWall(ms, tr, kitWinR, yB, liveWinL, yB, tB);
        AddWindow(ms, tr, liveWinL, yB, liveWinR, yB, tB);
        AddBearingWall(ms, tr, liveWinR, yB, balDoorL, yB, tB);
        AddBearingWall(ms, tr, balDoorR, yB, xR + hw, yB, tB);
        AddDoorSwing(ms, tr, balDoorL, yB, balDoorR, yB, hingeAtStart: true, swingIntoPositive: true);

        double hp = tP / 2;
        AddPartitionWall(ms, tr, balX0 - hp, balY0, balX1 + hp, balY0, tP);
        AddPartitionWall(ms, tr, balX0, balY0 - hp, balX0, yB - hw, tP);
        AddPartitionWall(ms, tr, balX1, balY0 - hp, balX1, yB - hw, tP);

        AddBearingWall(ms, tr, xR, yB - hw, xR, yT + hw, tB);

        double enterL = x0 + (leftW - doorE) * 0.55;
        double enterR = enterL + doorE;
        AddBearingWall(ms, tr, xR + hw, yT, xLive, yT, tB);
        AddBearingWall(ms, tr, xLive, yT, enterR, yT, tB);
        AddBearingWall(ms, tr, enterL, yT, xL - hw, yT, tB);
        AddDoorSwing(ms, tr, enterL, yT, enterR, yT, hingeAtStart: true, swingIntoPositive: true);

        AddBearingWall(ms, tr, xL, yB - hw, xL, yT + hw, tB);

        double liveDoorY0 = yBath + (corTop - door) * 0.50;
        AddBearingWall(ms, tr, xLive, yB, xLive, liveDoorY0, tB);
        AddBearingWall(ms, tr, xLive, liveDoorY0 + door, xLive, yT, tB);
        AddDoorSwing(ms, tr, xLive, liveDoorY0, xLive, liveDoorY0 + door,
            hingeAtStart: false, swingIntoPositive: false);

        double kitDoorL = xBath + (leftW - bathW - door) * 0.50;
        double kitDoorR = kitDoorL + door;
        if (kitDoorR > xLive - Mm(0.10))
        {
            kitDoorR = xLive - Mm(0.10);
            kitDoorL = kitDoorR - door;
        }

        AddPartitionWall(ms, tr, x0, yKit, kitDoorL, yKit, tP);
        AddPartitionWall(ms, tr, kitDoorR, yKit, xLive, yKit, tP);
        AddDoorSwing(ms, tr, kitDoorL, yKit, kitDoorR, yKit,
            hingeAtStart: true, swingIntoPositive: false);

        AddPartitionWall(ms, tr, x0, yBath, xBath + hp, yBath, tP);

        double bathDoorY0 = yKit + (bathD - door) * 0.55;
        AddPartitionWall(ms, tr, xBath, yKit - hp, xBath, bathDoorY0, tP);
        AddPartitionWall(ms, tr, xBath, bathDoorY0 + door, xBath, yBath + hp, tP);
        AddDoorSwing(ms, tr, xBath, bathDoorY0, xBath, bathDoorY0 + door,
            hingeAtStart: true, swingIntoPositive: false);

        double living = AreaM2FromMm(liveW, liveD);
        double kitchen = AreaM2FromMm(leftW, kitD);
        double bath = AreaM2FromMm(bathW, bathD);
        double corridor = AreaM2FromMm(leftW, corTop) + AreaM2FromMm(leftW - bathW, bathD);
        double balcony = AreaM2FromMm(balX1 - balX0, (yB - hw) - balY0);
        double auxTotal = kitchen + corridor + bath;
        double aptTotal = living + kitchen + corridor + bath;

        AddRoomMark(ms, tr, textStyleId, (xLive + x1) / 2 - Mm(0.35), (y0 + y1) / 2 + Mm(0.40), "1", living);
        AddRoomMark(ms, tr, textStyleId, (x0 + xLive) / 2, (y0 + yKit) / 2, "2", kitchen);
        AddRoomMark(ms, tr, textStyleId, (x0 + xBath) / 2, (yKit + yBath) / 2, "3", bath);
        AddRoomMark(ms, tr, textStyleId, (xBath + xLive) / 2, (yBath + y1) / 2, "4", corridor);
        AddRoomMark(ms, tr, textStyleId, (balX0 + balX1) / 2, (balY0 + yB - hw) / 2, "1а", balcony, small: true);

        double dimH = Mm(0.18);
        double off = Mm(0.38);   
        double offP = Mm(0.32);  
        double offB = Mm(0.30);  

        AddWallLength(ms, tr, textStyleId, xL, y0, xL, yKit, dimH, +off, 0);    
        AddWallLength(ms, tr, textStyleId, xL, yKit, xL, yBath, dimH, +off, 0); 
        AddWallLength(ms, tr, textStyleId, xL, yBath, xL, y1, dimH, +off, 0);   
        AddWallLength(ms, tr, textStyleId, xR, y0, xR, y1, dimH, -off, 0);
        AddWallLength(ms, tr, textStyleId, xLive, yT, x1, yT, dimH, 0, -off);   
        AddWallLength(ms, tr, textStyleId, x0, yT, xLive, yT, dimH, 0, -off);  
        AddWallLength(ms, tr, textStyleId, x0, yB, xLive, yB, dimH, 0, +off);
        AddWallLength(ms, tr, textStyleId, xLive, yB, x1, yB, dimH, 0, +off);

        AddWallLength(ms, tr, textStyleId, xLive, y0, xLive, liveDoorY0, dimH, -off, 0);
        AddWallLength(ms, tr, textStyleId, xLive, liveDoorY0 + door, xLive, y1, dimH, -off, 0);

        AddWallLength(ms, tr, textStyleId, x0, yKit, kitDoorL, yKit, dimH, 0, +offP);
        AddWallLength(ms, tr, textStyleId, kitDoorR, yKit, xLive, yKit, dimH, 0, +offP);
        AddWallLength(ms, tr, textStyleId, x0, yBath, xBath, yBath, dimH, 0, -offP);
        AddWallLength(ms, tr, textStyleId, xBath, yKit, xBath, bathDoorY0, dimH, +offP, 0);
        AddWallLength(ms, tr, textStyleId, xBath, bathDoorY0 + door, xBath, yBath, dimH, +offP, 0);

        AddWallLength(ms, tr, textStyleId, balX0, balY0, balX1, balY0, dimH, 0, -offB);
        AddWallLength(ms, tr, textStyleId, balX0, balY0, balX0, yB - hw, dimH, -offB, 0);
        AddWallLength(ms, tr, textStyleId, balX1, balY0, balX1, yB - hw, dimH, +offB, 0);

        double tableX = xR + Mm(2.6);
        double tableYTop = yT - Mm(0.10);
        double tableW = Mm(0.90) + Mm(3.40) + Mm(1.20) + Mm(1.20);
        DrawExplicationTable(ms, tr, textStyleId, tableX, tableYTop,
            living, balcony, kitchen, bath, corridor, aptTotal, auxTotal, Mm);

        double legX = xL;
        double legY = balY0 - Mm(2.50);
        AddBearingWall(ms, tr, legX, legY, legX + Mm(0.70), legY, tB * 0.65);
        AddTextLeft(ms, tr, textStyleId, legX + Mm(0.90), legY, "— несущие стены", Mm(0.22), "Текст");
        AddPartitionWall(ms, tr, legX, legY - Mm(0.55), legX + Mm(0.70), legY - Mm(0.55), tP);
        AddTextLeft(ms, tr, textStyleId, legX + Mm(0.90), legY - Mm(0.55), "— не несущие стены", Mm(0.22), "Текст");

        string areaTitle = areaM2.ToString("0.#", Ru);
        double sheetLeft = Math.Min(xL - Mm(0.70), balX0 - Mm(0.55));
        double sheetRight = tableX + tableW + Mm(0.25);
        double sheetTop = yT + Mm(2.40);
        AddText(ms, tr, textStyleId, (sheetLeft + sheetRight) / 2, sheetTop - Mm(0.15),
            $"План однокомнатной квартиры {areaTitle} м²", Mm(0.36), "Текст");

        tr.Commit();
        return new FlatPlanResult(aptTotal, living, kitchen, corridor, bath, balcony, xR, yT - balY0);
    }

    private static string FormatMm(double drawingMm) =>
        $"{Math.Round(drawingMm):0}";

    private static string FormatArea(double a) => a.ToString("0.0", Ru);

    private static void AddWallLength(
        BlockTableRecord ms, Transaction tr, ObjectId textStyleId,
        double x1, double y1, double x2, double y2,
        double height, double ox, double oy)
    {
        var dx = x2 - x1;
        var dy = y2 - y1;
        var len = Math.Sqrt(dx * dx + dy * dy);
        if (len < 500.0) return;

        double rot = Math.Abs(dy) >= Math.Abs(dx) ? Math.PI / 2.0 : 0.0;
        AddText(ms, tr, textStyleId, (x1 + x2) / 2 + ox, (y1 + y2) / 2 + oy,
            FormatMm(len), height, "Размеры", rot);
    }

    private static void DrawExplicationTable(
        BlockTableRecord ms, Transaction tr, ObjectId textStyleId,
        double x, double yTop,
        double living, double balcony, double kitchen, double bath, double corridor,
        double total, double aux,
        Func<double, double> Mm)
    {
        double rowH = Mm(0.42);
        double h1 = Mm(0.55);
        double colNo = Mm(0.90);
        double colName = Mm(3.40);
        double colLive = Mm(1.20);
        double colAux = Mm(1.20);
        double w = colNo + colName + colLive + colAux;
        double th = Mm(0.20);

        double headerH = h1 + rowH;
        double bodyH = 5 * rowH;
        double footH = 2 * rowH;
        double h = headerH + bodyH + footH;

        AddTableLine(ms, tr, x, yTop, x + w, yTop);
        AddTableLine(ms, tr, x, yTop - h, x + w, yTop - h);
        AddTableLine(ms, tr, x, yTop, x, yTop - h);
        AddTableLine(ms, tr, x + w, yTop, x + w, yTop - h);

        double yMergeTop = yTop - h + rowH;
        AddTableLine(ms, tr, x + colNo, yTop, x + colNo, yTop - h);
        AddTableLine(ms, tr, x + colNo + colName, yTop, x + colNo + colName, yTop - h);
        AddTableLine(ms, tr, x + colNo + colName + colLive, yTop - h1, x + colNo + colName + colLive, yMergeTop);

        AddTableLine(ms, tr, x + colNo + colName, yTop - h1, x + w, yTop - h1);
        AddTableLine(ms, tr, x, yTop - headerH, x + w, yTop - headerH);

        double headerMidY = yTop - headerH / 2;
        AddText(ms, tr, textStyleId, x + colNo / 2, headerMidY + th * 0.70, "№", th, "Таблица");
        AddText(ms, tr, textStyleId, x + colNo / 2, headerMidY - th * 0.70, "пом", th, "Таблица");
        AddText(ms, tr, textStyleId, x + colNo + colName / 2, headerMidY, "Помещение", th, "Таблица");
        AddText(ms, tr, textStyleId, x + colNo + colName + (colLive + colAux) / 2, yTop - h1 / 2, "Площадь", th, "Таблица");
        AddText(ms, tr, textStyleId, x + colNo + colName + colLive / 2, yTop - h1 - rowH / 2, "жилая", th * 0.9, "Таблица");
        AddText(ms, tr, textStyleId, x + colNo + colName + colLive + colAux / 2, yTop - h1 - rowH / 2, "вспом.", th * 0.9, "Таблица");

        double y = yTop - headerH;
        double namePad = Mm(0.12);
        void Row(string no, string name, string liveVal, string auxVal)
        {
            AddTableLine(ms, tr, x, y - rowH, x + w, y - rowH);
            AddText(ms, tr, textStyleId, x + colNo / 2, y - rowH / 2, no, th, "Таблица");
            AddTextLeft(ms, tr, textStyleId, x + colNo + namePad, y - rowH / 2, name, th, "Таблица");
            AddText(ms, tr, textStyleId, x + colNo + colName + colLive / 2, y - rowH / 2, liveVal, th, "Таблица");
            AddText(ms, tr, textStyleId, x + colNo + colName + colLive + colAux / 2, y - rowH / 2, auxVal, th, "Таблица");
            y -= rowH;
        }

        Row("1", "Жилая комната", FormatArea(living), "");
        Row("1а", "Балкон", "", FormatArea(balcony));
        Row("2", "Кухня", "", FormatArea(kitchen));
        Row("3", "Санузел совмещ.", "", FormatArea(bath));
        Row("4", "Коридор", "", FormatArea(corridor));

        AddTableLine(ms, tr, x, y - rowH, x + w, y - rowH);
        AddTextLeft(ms, tr, textStyleId, x + colNo + namePad, y - rowH / 2, "Итого:", th, "Таблица");
        AddText(ms, tr, textStyleId, x + colNo + colName + colLive / 2, y - rowH / 2, FormatArea(living), th, "Таблица");
        AddText(ms, tr, textStyleId, x + colNo + colName + colLive + colAux / 2, y - rowH / 2, FormatArea(aux), th, "Таблица");
        y -= rowH;

        AddTextLeft(ms, tr, textStyleId, x + colNo + namePad, y - rowH / 2, "Общая площадь:", th, "Таблица");
        AddText(ms, tr, textStyleId,
            x + colNo + colName + (colLive + colAux) / 2, y - rowH / 2,
            FormatArea(total), th, "Таблица");

        AddTextLeft(ms, tr, textStyleId, x, yTop - h - Mm(0.35),
            "* Площадь балкона в общую площадь не входит", th * 0.85, "Таблица");
    }

    private static ObjectId EnsureTimesNewRoman(Database db)
    {
        const string styleName = "TNR_FLATPLAN";
        using var tr = db.TransactionManager.StartTransaction();
        var tst = (TextStyleTable)tr.GetObject(db.TextStyleTableId, OpenMode.ForRead);
        if (tst.Has(styleName))
        {
            var existing = tst[styleName];
            tr.Commit();
            return existing;
        }

        tst.UpgradeOpen();
        var style = new TextStyleTableRecord { Name = styleName };
        try
        {
            style.Font = new FontDescriptor("Times New Roman", false, false, 0, 0);
        }
        catch
        {
            try { style.FileName = "times.ttf"; }
            catch { }
        }

        var id = tst.Add(style);
        tr.AddNewlyCreatedDBObject(style, true);
        tr.Commit();
        return id;
    }

    private static void EnsureLayer(Database db, string name)
    {
        using var tr = db.TransactionManager.StartTransaction();
        var lt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
        if (!lt.Has(name))
        {
            lt.UpgradeOpen();
            var layer = new LayerTableRecord { Name = name };
            lt.Add(layer);
            tr.AddNewlyCreatedDBObject(layer, true);
        }
        tr.Commit();
    }

    private static void AddBearingWall(
        BlockTableRecord ms, Transaction tr,
        double x1, double y1, double x2, double y2, double width) =>
        AddWallRect(ms, tr, x1, y1, x2, y2, width, "Стены", fillSolid: true);

    private static void AddPartitionWall(
        BlockTableRecord ms, Transaction tr,
        double x1, double y1, double x2, double y2, double width) =>
        AddWallRect(ms, tr, x1, y1, x2, y2, width, "Перегородки", fillSolid: false);

    private static void AddWallRect(
        BlockTableRecord ms, Transaction tr,
        double x1, double y1, double x2, double y2, double width,
        string layer, bool fillSolid)
    {
        var dx = x2 - x1;
        var dy = y2 - y1;
        var len = Math.Sqrt(dx * dx + dy * dy);
        if (len < 1e-6) return;

        var nx = -dy / len;
        var ny = dx / len;
        var hw = width / 2;

        var pl = new Polyline { Closed = true, Layer = layer };
        pl.AddVertexAt(0, new Point2d(x1 + nx * hw, y1 + ny * hw), 0, 0, 0);
        pl.AddVertexAt(1, new Point2d(x2 + nx * hw, y2 + ny * hw), 0, 0, 0);
        pl.AddVertexAt(2, new Point2d(x2 - nx * hw, y2 - ny * hw), 0, 0, 0);
        pl.AddVertexAt(3, new Point2d(x1 - nx * hw, y1 - ny * hw), 0, 0, 0);
        ms.AppendEntity(pl);
        tr.AddNewlyCreatedDBObject(pl, true);

        if (!fillSolid) return;

        try
        {
            var hatch = new Hatch();
            ms.AppendEntity(hatch);
            tr.AddNewlyCreatedDBObject(hatch, true);
            hatch.Layer = layer;
            hatch.SetHatchPattern(HatchPatternType.PreDefined, "SOLID");
            hatch.Associative = false;
            hatch.AppendLoop(HatchLoopTypes.External, new ObjectIdCollection { pl.ObjectId });
            hatch.EvaluateHatch(true);
        }
        catch
        {
            
        }
    }

    private static void AddWindow(
        BlockTableRecord ms, Transaction tr,
        double x1, double y1, double x2, double y2, double wallWidth)
    {
        var dx = x2 - x1;
        var dy = y2 - y1;
        var len = Math.Sqrt(dx * dx + dy * dy);
        if (len < 1e-6) return;

        var nx = -dy / len;
        var ny = dx / len;
        var o = wallWidth * 0.22;

        void Line(double ax, double ay, double bx, double by)
        {
            var l = new Line(new Point3d(ax, ay, 0), new Point3d(bx, by, 0)) { Layer = "Окна" };
            ms.AppendEntity(l);
            tr.AddNewlyCreatedDBObject(l, true);
        }

        Line(x1 + nx * o, y1 + ny * o, x2 + nx * o, y2 + ny * o);
        Line(x1 - nx * o, y1 - ny * o, x2 - nx * o, y2 - ny * o);
        Line(x1 + nx * o, y1 + ny * o, x1 - nx * o, y1 - ny * o);
        Line(x2 + nx * o, y2 + ny * o, x2 - nx * o, y2 - ny * o);
    }

    private static void AddDoorSwing(
        BlockTableRecord ms, Transaction tr,
        double x1, double y1, double x2, double y2,
        bool hingeAtStart, bool swingIntoPositive)
    {
        var dx = x2 - x1;
        var dy = y2 - y1;
        var len = Math.Sqrt(dx * dx + dy * dy);
        if (len < 1e-6) return;

        var ux = dx / len;
        var uy = dy / len;
        var nx = -uy;
        var ny = ux;
        if (!swingIntoPositive)
        {
            nx = -nx;
            ny = -ny;
        }

        double hx = hingeAtStart ? x1 : x2;
        double hy = hingeAtStart ? y1 : y2;

        var leaf = new Line(
            new Point3d(hx, hy, 0),
            new Point3d(hx + nx * len, hy + ny * len, 0))
        { Layer = "Двери" };
        ms.AppendEntity(leaf);
        tr.AddNewlyCreatedDBObject(leaf, true);

        double closedAngle = Math.Atan2(hingeAtStart ? uy : -uy, hingeAtStart ? ux : -ux);
        double openAngle = Math.Atan2(ny, nx);
        double a0 = closedAngle;
        double a1 = openAngle;
        while (a1 <= a0) a1 += Math.PI * 2;
        if (a1 - a0 > Math.PI)
        {
            a0 = openAngle;
            a1 = closedAngle;
            while (a1 <= a0) a1 += Math.PI * 2;
        }

        var arc = new Arc(new Point3d(hx, hy, 0), len, a0, a1) { Layer = "Двери" };
        ms.AppendEntity(arc);
        tr.AddNewlyCreatedDBObject(arc, true);
    }

    private static void AddRoomMark(
        BlockTableRecord ms, Transaction tr, ObjectId textStyleId,
        double x, double y, string number, double areaM2, bool small = false)
    {
        double r = small ? 160 : 200;
        double th = small ? 140 : 180;

        var circle = new Circle(new Point3d(x, y, 0), Vector3d.ZAxis, r) { Layer = "Текст" };
        ms.AppendEntity(circle);
        tr.AddNewlyCreatedDBObject(circle, true);
        AddText(ms, tr, textStyleId, x, y, number, th, "Текст");

        string area = FormatArea(areaM2);
        double ay = y - r - th * 0.85;
        AddText(ms, tr, textStyleId, x, ay, area, th * 0.85, "Текст");
        double tw = area.Length * th * 0.42;
        var ul = new Line(
            new Point3d(x - tw / 2, ay - th * 0.50, 0),
            new Point3d(x + tw / 2, ay - th * 0.50, 0))
        { Layer = "Текст" };
        ms.AppendEntity(ul);
        tr.AddNewlyCreatedDBObject(ul, true);
    }

    private static void AddTableLine(
        BlockTableRecord ms, Transaction tr,
        double x1, double y1, double x2, double y2)
    {
        var l = new Line(new Point3d(x1, y1, 0), new Point3d(x2, y2, 0)) { Layer = "Таблица" };
        ms.AppendEntity(l);
        tr.AddNewlyCreatedDBObject(l, true);
    }

    private static void AddText(
        BlockTableRecord ms, Transaction tr, ObjectId textStyleId,
        double x, double y, string text, double height, string layer,
        double rotation = 0) =>
        AddAlignedText(ms, tr, textStyleId, x, y, text, height, layer,
            TextHorizontalMode.TextCenter, rotation);

    private static void AddTextLeft(
        BlockTableRecord ms, Transaction tr, ObjectId textStyleId,
        double x, double y, string text, double height, string layer) =>
        AddAlignedText(ms, tr, textStyleId, x, y, text, height, layer,
            TextHorizontalMode.TextLeft);

    private static void AddAlignedText(
        BlockTableRecord ms, Transaction tr, ObjectId textStyleId,
        double x, double y, string text, double height, string layer,
        TextHorizontalMode horizontal, double rotation = 0)
    {
        var dbText = new DBText
        {
            Position = new Point3d(x, y, 0),
            Height = height,
            TextString = text,
            Layer = layer,
            Rotation = rotation,
            HorizontalMode = horizontal,
            VerticalMode = TextVerticalMode.TextVerticalMid,
            AlignmentPoint = new Point3d(x, y, 0)
        };
        if (!textStyleId.IsNull)
            dbText.TextStyleId = textStyleId;
        ms.AppendEntity(dbText);
        tr.AddNewlyCreatedDBObject(dbText, true);
    }
}

public sealed class FlatPlanResult
{
    public double TotalAreaM2 { get; }
    public double LivingM2 { get; }
    public double KitchenM2 { get; }
    public double CorridorM2 { get; }
    public double BathM2 { get; }
    public double BalconyM2 { get; }
    public double WidthMm { get; }
    public double DepthMm { get; }

    public FlatPlanResult(
        double totalAreaM2,
        double livingM2,
        double kitchenM2,
        double corridorM2,
        double bathM2,
        double balconyM2,
        double widthMm,
        double depthMm)
    {
        TotalAreaM2 = totalAreaM2;
        LivingM2 = livingM2;
        KitchenM2 = kitchenM2;
        CorridorM2 = corridorM2;
        BathM2 = bathM2;
        BalconyM2 = balconyM2;
        WidthMm = widthMm;
        DepthMm = depthMm;
    }
}
