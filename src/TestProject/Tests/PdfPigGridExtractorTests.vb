' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.IO
Imports CareLink
Imports FluentAssertions
Imports UglyToad.PdfPig.Core
Imports UglyToad.PdfPig.Fonts.Standard14Fonts
Imports UglyToad.PdfPig.Writer
Imports Xunit

Public Class PdfPigGridExtractorTests

    <Theory>
    <InlineData("Test01.pdf")>
    <InlineData("Test02.pdf")>
    <InlineData("Test03.pdf")>
    <InlineData("Test04.pdf")>
    <InlineData("Test05.pdf")>
    <InlineData("Test06.pdf")>
    <InlineData("Test07.pdf")>
    <InlineData("Test08.pdf")>
    <InlineData("Test09.pdf")>
    <InlineData("Test10.pdf")>
    Public Sub AutomaticallyDetectedAlertGridsMatchBaseline(fileName As String)
        Dim filePath As String = GetPdfFixturePath(fileName)
        RequirePdfFixture(filePath)
        Dim tables As Dictionary(Of String, StringTable) = LoadPdfTableBaseline(fileName)
        For Each kind As String In {"High", "Low"}
            Dim physical As StringTable = DetectAlertGrid(filePath,
                                                          pageNumber:=1,
                                                          alertKind:=kind)
            Dim merged As StringTable = MergeTimeAndValue(physical)
            Dim spire As StringTable =
                tables(key:=$"Start {kind}").PdfTableToStringTable(tableHeader:=$"Start {kind}")
            Assert.Equal(expected:=spire.Rows.Count - 1,
                         actual:=merged.Rows.Count)
            For index As Integer = 0 To merged.Rows.Count - 1
                Dim expected As IEnumerable(Of String) =
                    spire.Rows(index:=index + 1).Columns.Select(selector:=AddressOf NormalizeBaselineCell)
                Assert.Equal(expected,
                             actual:=merged.Rows(index).Columns)
            Next
        Next
    End Sub

    <Theory>
    <InlineData("Test01.pdf")>
    <InlineData("Test02.pdf")>
    <InlineData("Test03.pdf")>
    <InlineData("Test04.pdf")>
    <InlineData("Test05.pdf")>
    <InlineData("Test06.pdf")>
    <InlineData("Test07.pdf")>
    <InlineData("Test08.pdf")>
    <InlineData("Test09.pdf")>
    <InlineData("Test10.pdf")>
    Public Sub AutomaticallyDetectedBasalScheduleGridsMatchBaseline(fileName As String)
        Dim filePath As String = GetPdfFixturePath(fileName)
        RequirePdfFixture(filePath)
        Dim tables As Dictionary(Of String, StringTable) = LoadPdfTableBaseline(fileName)
        For tableIndex As Integer = 0 To 7
            Dim pageNumber As Integer = If(tableIndex < 3,
                                           0,
                                           1)
            Dim pageIndex As Integer = If(tableIndex < 3,
                                          tableIndex,
                                          tableIndex - 3)
            Dim physical As StringTable =
                DetectBasalScheduleGrid(filePath,
                                        pageNumber,
                                        index:=pageIndex)
            Dim merged As StringTable = MergeTimeAndValue(physical)
            Dim spire As StringTable = tables(key:=$"Time U/Hr({tableIndex + 1})").
                PdfTableToStringTable(tableHeader:="Time U/Hr")
            Dim total As StringTable = DetectBasalTotal(filePath, pageNumber, index:=pageIndex)
            Dim spireTotal As StringTable = tables(key:=$"24 Hour Total({tableIndex + 1})").
                PdfTableToStringTable(tableHeader:="24-Hour")
            Assert.Single(collection:=total.Rows)
            Assert.Equal(expected:=spireTotal.Rows(index:=0).Columns.Select(selector:=AddressOf NormalizeBaselineCell),
                         actual:=total.Rows(index:=0).Columns)
            Assert.Equal(expected:=spire.Rows.Count - 1,
                         actual:=merged.Rows.Count)
            For rowIndex As Integer = 0 To merged.Rows.Count - 1
                Dim expected As IEnumerable(Of String) =
                    spire.Rows(index:=rowIndex + 1).Columns.Select(selector:=AddressOf NormalizeBaselineCell)
                Assert.Equal(expected,
                             actual:=merged.Rows(index:=rowIndex).Columns)
            Next
            Dim expectedRecord As New NamedBasalRecord()
            expectedRecord.InitializeFromPdfTable(table:=tables(key:=$"24 Hour Total({tableIndex + 1})"),
                                                  isActive:=False)
            expectedRecord.UpdateBasalRates(sTable:=spire)

            Dim actualRecord As New NamedBasalRecord With {
                .Total24Hour = total.GetSingleLineValue(Of String)(key:="24-Hour", endsWith:="Total")}
            merged.Rows.Insert(index:=0, item:=New StringTable.Row(columns:=New List(Of String) From {"Time U/Hr"}))
            actualRecord.UpdateBasalRates(sTable:=merged)
            Assert.Equal(expected:=expectedRecord.Total24Hour,
                         actual:=actualRecord.Total24Hour)
            Assert.Equal(expected:=expectedRecord.IsValid,
                         actual:=actualRecord.IsValid)

            Dim selector As Func(Of BasalRateRecord, TimeOnly) =
                Function(rate As BasalRateRecord)
                    Return rate.Time
                End Function
            Assert.Equal(expected:=expectedRecord.BasalRates.Select(selector),
                         actual:=actualRecord.BasalRates.Select(selector))

            Dim selector1 As Func(Of BasalRateRecord, Double) =
                Function(rate As BasalRateRecord)
                    Return rate.UnitsPerHr
                End Function
            Assert.Equal(expected:=expectedRecord.BasalRates.Select(selector:=selector1),
                         actual:=actualRecord.BasalRates.Select(selector:=selector1))
        Next
        Dim testCode As Action
        testCode = Sub()
                       DetectBasalScheduleGrid(filePath,
                                               pageNumber:=0,
                                               index:=3)
                   End Sub
        Assert.Throws(Of ArgumentOutOfRangeException)(testCode)

        testCode = Sub()
                       DetectBasalTotal(filePath,
                                        pageNumber:=0,
                                        index:=-1)
                   End Sub
        Assert.Throws(Of ArgumentOutOfRangeException)(testCode)
    End Sub

    <Theory>
    <InlineData("Test01.pdf")>
    <InlineData("Test02.pdf")>
    <InlineData("Test03.pdf")>
    <InlineData("Test04.pdf")>
    <InlineData("Test05.pdf")>
    <InlineData("Test06.pdf")>
    <InlineData("Test07.pdf")>
    <InlineData("Test08.pdf")>
    <InlineData("Test09.pdf")>
    <InlineData("Test10.pdf")>
    Public Sub AutomaticallyDetectedBolusScheduleGridsMatchBaseline(fileName As String)
        Dim filePath As String = GetPdfFixturePath(fileName)
        RequirePdfFixture(filePath)
        Dim tables As Dictionary(Of String, StringTable) = LoadPdfTableBaseline(fileName)
        For Each kind As String In {"Ratio", "Sensitivity", "Low"}
            Dim physical As StringTable = DetectBolusScheduleGrid(filePath, pageNumber:=0, kind)
            Dim merged As StringTable = MergeTimeAndValue(physical)
            Dim spire As StringTable = tables(key:=$"Time {kind}").PdfTableToStringTable(tableHeader:=$"Time {kind}")
            Assert.Equal(expected:=spire.Rows.Count - 1,
                         actual:=merged.Rows.Count)
            For index As Integer = 0 To merged.Rows.Count - 1
                Dim expected As IEnumerable(Of String) =
                    spire.Rows(index:=index + 1).Columns.Select(selector:=AddressOf NormalizeBaselineCell)
                Assert.Equal(expected,
                             actual:=merged.Rows(index).Columns)
            Next
        Next
    End Sub

    <Theory>
    <InlineData("Test01.pdf")>
    <InlineData("Test02.pdf")>
    <InlineData("Test03.pdf")>
    <InlineData("Test04.pdf")>
    <InlineData("Test05.pdf")>
    <InlineData("Test06.pdf")>
    <InlineData("Test07.pdf")>
    <InlineData("Test08.pdf")>
    <InlineData("Test09.pdf")>
    <InlineData("Test10.pdf")>
    Public Sub AutomaticallyDetectedPresetGridsMatchBaseline(fileName As String)
        Dim filePath As String = GetPdfFixturePath(fileName)
        RequirePdfFixture(filePath)
        Dim tables As Dictionary(Of String, StringTable) = LoadPdfTableBaseline(fileName)
        For Each kind As String In {"Normal", "Rate"}
            Dim count As Integer = If(kind = "Normal", 1, 2)
            For tableIndex As Integer = 0 To count - 1
                Dim physical As StringTable =
                    DetectPresetGrid(filePath,
                                     pageNumber:=0,
                                     kind,
                                     index:=tableIndex)
                Dim merged As StringTable =
                    If(kind = "Normal",
                       MergePresetBolusCells(physical),
                       MergeTimeAndValue(physical))
                Dim key As String = If(kind = "Normal",
                                       "Name Normal",
                                       $"Name Rate({tableIndex + 1})")
                Dim spire As StringTable = tables(key).PdfTableToStringTable(tableHeader:=$"Name {kind}")
                Assert.Equal(expected:=spire.Rows.Count - 1,
                             actual:=merged.Rows.Count)
                For rowIndex As Integer = 0 To merged.Rows.Count - 1
                    Dim cells As List(Of String) = merged.Rows(index:=rowIndex).Columns

                    Dim expected As IEnumerable(Of String) =
                        spire.Rows(index:=rowIndex + 1).Columns.Select(selector:=AddressOf NormalizeBaselineCell)
                    Assert.Equal(expected,
                                 actual:=cells)
                Next
            Next
        Next
    End Sub

    <Theory>
    <InlineData("Test01.pdf")>
    <InlineData("Test02.pdf")>
    <InlineData("Test03.pdf")>
    <InlineData("Test04.pdf")>
    <InlineData("Test05.pdf")>
    <InlineData("Test06.pdf")>
    <InlineData("Test07.pdf")>
    <InlineData("Test08.pdf")>
    <InlineData("Test09.pdf")>
    <InlineData("Test10.pdf")>
    Public Sub AutomaticallyDetectedReminderGridsMatchBaseline(fileName As String)
        Dim filePath As String = GetPdfFixturePath(fileName)
        RequirePdfFixture(filePath)
        Dim tables As Dictionary(Of String, StringTable) = LoadPdfTableBaseline(fileName)
        For Each kind As String In {"Start", "Time"}
            Dim physical As StringTable = DetectReminderGrid(filePath, pageNumber:=1, kind)
            Dim merged As StringTable = MergeTimeAndValue(physical)
            Dim spire As StringTable = tables(key:=$"Name {kind}").PdfTableToStringTable(tableHeader:=$"Name {kind}")
            Assert.Equal(expected:=spire.Rows.Count - 1,
                         actual:=merged.Rows.Count)
            For index As Integer = 0 To merged.Rows.Count - 1
                Dim expected As IEnumerable(Of String) =
                    spire.Rows(index:=index + 1).Columns.Select(selector:=AddressOf NormalizeBaselineCell)
                Assert.Equal(expected,
                             actual:=merged.Rows(index).Columns)
            Next
        Next
    End Sub

    <Theory>
    <InlineData("Test01.pdf")>
    <InlineData("Test02.pdf")>
    <InlineData("Test03.pdf")>
    <InlineData("Test04.pdf")>
    <InlineData("Test05.pdf")>
    <InlineData("Test06.pdf")>
    <InlineData("Test07.pdf")>
    <InlineData("Test08.pdf")>
    <InlineData("Test09.pdf")>
    <InlineData("Test10.pdf")>
    Public Sub DetectedSettingsBlocksMatchBaseline(fileName As String)
        Dim filePath As String = GetPdfFixturePath(fileName)
        RequirePdfFixture(filePath)
        Dim tables As Dictionary(Of String, StringTable) = LoadPdfTableBaseline(fileName)
        For Each kind As String In {"Bolus Wizard", "Easy Bolus", "Low Reservoir", "Block Mode"}
            Dim pageNumber As Integer = If(kind = "Bolus Wizard" OrElse kind = "Easy Bolus", 0, 1)
            Dim actual As StringTable = DetectSettingsBlock(filePath, pageNumber, kind)
            Dim expected As StringTable = tables(key:=kind).PdfTableToStringTable(tableHeader:=kind)
            Assert.Equal(expected:=expected.Rows.Count,
                         actual:=actual.Rows.Count)
            For index As Integer = 0 To expected.Rows.Count - 1
                Dim cells As IEnumerable(Of String) =
                    expected.Rows(index).Columns.Select(selector:=AddressOf NormalizeBaselineCell)
                Assert.Equal(expected:=cells,
                             actual:=actual.Rows(index).Columns)
            Next
        Next
        For Each kind As String In {"Sensor", "SmartGuard", "Calibration Reminder", "Auto Calibration"}
            If Not tables.ContainsKey(key:=kind) Then Continue For
            Dim actual As StringTable = DetectSensorBlock(filePath, pageNumber:=1, kind)
            Dim expected As StringTable = tables(key:=kind).PdfTableToStringTable(tableHeader:=kind)
            Assert.Equal(expected:=expected.Rows.Count,
                         actual:=actual.Rows.Count)
            For index As Integer = 0 To expected.Rows.Count - 1
                Dim cells As IEnumerable(Of String) =
                    expected.Rows(index).Columns.Select(selector:=AddressOf NormalizeBaselineCell)
                Assert.Equal(expected:=cells,
                             actual:=actual.Rows(index).Columns)
            Next
        Next
    End Sub

    <Fact>
    Public Sub GridRetainsEmptyCellsAndSortsWordsByPosition()
        Dim filePath As String = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.pdf")
        Try
            Using builder As New PdfDocumentBuilder()
                Dim font As PdfDocumentBuilder.AddedFont = builder.AddStandard14Font(type:=Standard14Font.Helvetica)
                Dim page As PdfPageBuilder = builder.AddPage(width:=400, height:=400)
                page.AddText(text:="last",
                             fontSize:=10,
                             position:=New PdfPoint(x:=220, y:=340),
                             font)
                page.AddText(text:="lower",
                             fontSize:=10,
                             position:=New PdfPoint(x:=20, y:=290),
                             font)
                page.AddText(text:="continuation",
                             fontSize:=10,
                             position:=New PdfPoint(x:=20, y:=325),
                             font)
                page.AddText(text:="inside",
                             fontSize:=10,
                             position:=New PdfPoint(x:=120, y:=340),
                             font)
                page.AddText(text:="first",
                             fontSize:=10,
                             position:=New PdfPoint(x:=20, y:=340),
                             font)
                page.AddText(text:="SmartGuard",
                             fontSize:=10,
                             position:=New PdfPoint(x:=20, y:=200),
                             font)
                File.WriteAllBytes(path:=filePath,
                                   bytes:=builder.Build())
            End Using

            Dim columnEdges As IReadOnlyList(Of Double) =
                {0.0, 100.0, 200.0, 300.0}

            Dim rowEdges As IReadOnlyList(Of Double) =
                {360.0, 320.0, 270.0}
            Dim table As StringTable =
                ExtractPdfPigGrid(filePath,
                                  pageNumber:=0,
                                  columnEdges:=columnEdges,
                                  rowEdges:=rowEdges)
            Assert.Equal(expected:=2,
                         actual:=table.Rows.Count)
            Dim expected As IEnumerable(Of String) =
                {"first continuation", "inside", "last"}
            Assert.Equal(expected,
                         actual:=table.Rows(index:=0).Columns)
            expected = {"lower", "", ""}
            Assert.Equal(expected,
                         actual:=table.Rows(index:=1).Columns)
            Dim header As PdfRectangle() = {
                New PdfRectangle(x1:=0.0, y1:=360.0, x2:=100.0, y2:=370.0),
                New PdfRectangle(x1:=100.0, y1:=360.0, x2:=200.0, y2:=370.0),
                New PdfRectangle(x1:=200.0, y1:=360.0, x2:=300.0, y2:=370.0)}
            Dim physicalRow As PdfRectangle() = {
                New PdfRectangle(x1:=0.0, y1:=320.0, x2:=200.0, y2:=360.0),
                New PdfRectangle(x1:=200.0, y1:=320.0, x2:=300.0, y2:=360.0)}
            Dim widths As Integer() = MapHorizontalSpans(header, row:=physicalRow)
            Dim integers As Integer() = New Integer() {1, 1, 1}
            Dim merged As StringTable =
                ExtractPdfPigGrid(filePath,
                                  pageNumber:=0,
                                  columnEdges,
                                  rowEdges,
                                  spanWidths:=New List(Of Integer()) From {widths, integers})
            expected = {"first inside continuation", "", "last"}
            Assert.Equal(expected,
                         actual:=merged.Rows(index:=0).Columns)
            expected = {"lower", "", ""}
            Assert.Equal(expected,
                         actual:=merged.Rows(index:=1).Columns)
            Dim testCode As Action =
                Sub()
                    Dim columnEdges1 As IReadOnlyList(Of Double) =
                        {0.0, 0.0}
                    Dim rowEdges1 As IReadOnlyList(Of Double) =
                        {360.0, 320.0}
                    ExtractPdfPigGrid(filePath,
                                      pageNumber:=0,
                                      columnEdges:=columnEdges1,
                                      rowEdges:=rowEdges1)
                End Sub

            Assert.Throws(Of ArgumentException)(testCode)
            testCode =
                Sub()
                    Dim columnEdges2 As IReadOnlyList(Of Double) =
                        {0.0, 100.0}
                    Dim rowEdges2 As IReadOnlyList(Of Double) =
                        {320.0, 360.0}
                    ExtractPdfPigGrid(filePath,
                                      pageNumber:=0,
                                      columnEdges:=columnEdges2,
                                      rowEdges:=rowEdges2)
                End Sub

            Assert.Throws(Of ArgumentException)(testCode)
            testCode =
                Sub()
                    Dim integers1 As Integer() = New Integer() {2, 1}
                    Dim spanWidths As New List(Of Integer()) From {integers1}

                    Dim columnEdges3 As IReadOnlyList(Of Double) =
                        {0.0, 100.0, 200.0}
                    Dim rowEdges3 As IReadOnlyList(Of Double) =
                        {360.0, 320.0}
                    ExtractPdfPigGrid(filePath,
                                      pageNumber:=0,
                                      columnEdges:=columnEdges3,
                                      rowEdges:=rowEdges3,
                                      spanWidths)
                End Sub
            Assert.Throws(Of ArgumentException)(testCode)

            testCode =
                Sub()
                    DetectAlertGrid(filePath,
                                    pageNumber:=0,
                                    alertKind:="High")
                End Sub
            ' The alert fallback reads the second page, which this one-page PDF does not have.
            Assert.Throws(Of ArgumentOutOfRangeException)(testCode)

            ' With no matching grid, the basal schedule falls back to an empty table.
            Assert.Empty(collection:=DetectBasalScheduleGrid(filePath,
                                                             pageNumber:=0,
                                                             index:=0).Rows)

            testCode =
                Sub()
                    DetectBasalTotal(filePath,
                                     pageNumber:=0,
                                     index:=0)
                End Sub

            Assert.Throws(Of InvalidDataException)(testCode)
            testCode =
                Sub()
                    DetectBolusScheduleGrid(filePath,
                                            pageNumber:=0,
                                            kind:="Unknown")
                End Sub

            Assert.Throws(Of ArgumentException)(testCode)
            Assert.Null([object]:=DetectSensorBlock(filePath,
                                                    pageNumber:=0,
                                                    kind:="Auto Calibration",
                                                    allowAbsent:=True))

            testCode =
                Sub()
                    DetectSensorBlock(filePath,
                                      pageNumber:=0,
                                      kind:="SmartGuard",
                                      allowAbsent:=True)
                End Sub
            Assert.Throws(Of InvalidDataException)(testCode)
        Finally
            If File.Exists(path:=filePath) Then File.Delete(path:=filePath)
        End Try
    End Sub

    <Fact>
    Public Sub HorizontalSpansAreDetectedAndMisalignedRowsRejected()
        Dim header As PdfRectangle() = {
            New PdfRectangle(x1:=0.0, y1:=90.0, x2:=30.0, y2:=100.0),
            New PdfRectangle(x1:=30.5, y1:=90.0, x2:=60.0, y2:=100.0),
            New PdfRectangle(x1:=60.5, y1:=90.0, x2:=90.0, y2:=100.0)}
        Dim merged As PdfRectangle() = {
            New PdfRectangle(x1:=0.0, y1:=80.0, x2:=60.0, y2:=89.5),
            New PdfRectangle(x1:=60.5, y1:=80.0, x2:=90.0, y2:=89.5)}
        Dim expected As Integer() = {2, 0, 1}
        Assert.Equal(expected,
                     actual:=MapHorizontalSpans(header, row:=merged))
        Dim badRow As PdfRectangle() = {
            New PdfRectangle(x1:=0.0, y1:=80.0, x2:=50.0, y2:=89.5),
            New PdfRectangle(x1:=50.5, y1:=80.0, x2:=90.0, y2:=89.5)}
        Assert.Throws(Of InvalidDataException)(
            testCode:=Sub()
                          MapHorizontalSpans(header, row:=badRow)
                      End Sub)
        Assert.Throws(Of InvalidDataException)(
            testCode:=Sub()
                          MapHorizontalSpans(header,
                                             row:={New PdfRectangle(x1:=0.0, y1:=80.0, x2:=30.0, y2:=89.5)})
                      End Sub)
    End Sub

    <Fact>
    Public Sub SparseHorizontalSpansPreserveGapsAndRejectMisalignment()
        Dim header As PdfRectangle() = {
            New PdfRectangle(x1:=0, y1:=90, x2:=30, y2:=100),
            New PdfRectangle(x1:=30, y1:=90, x2:=60, y2:=100),
            New PdfRectangle(x1:=60, y1:=90, x2:=90, y2:=100),
            New PdfRectangle(x1:=90, y1:=90, x2:=120, y2:=100)}
        Dim row As PdfRectangle() = {
            New PdfRectangle(x1:=0, y1:=80, x2:=30, y2:=89),
            New PdfRectangle(x1:=60, y1:=80, x2:=90, y2:=89)}

        MapHorizontalSpans(header, row, allowMissingCells:=True).Should().Equal(1, 1, 1, 1)

        Dim misaligned As PdfRectangle() = {
            New PdfRectangle(x1:=0, y1:=80, x2:=30, y2:=89),
            New PdfRectangle(x1:=65, y1:=80, x2:=90, y2:=89)}
        Dim act As Action = Sub() MapHorizontalSpans(header, row:=misaligned, allowMissingCells:=True)
        act.Should().Throw(Of InvalidDataException)()
    End Sub

    <Fact>
    Public Sub LowAlertsParseAllEightPopulatedRows()
        Dim sTable As New StringTable()
        sTable.Add(r:=New StringTable.Row(columns:=New List(Of String) From {"Start Low Time (mg/dL)"}))
        For hour As Integer = 0 To 7
            Dim columns As New List(Of String) From {
                $"{hour}:00 70",
                "Off",
                "",
                "",
                ""
            }
            sTable.Add(r:=New StringTable.Row(columns))
        Next
        Dim alerts As New LowAlertsRecord()
        Dim lines As New List(Of String) From {"Low Alerts On (Snooze 0:20)"}

        alerts.InitializeFromStringTable(sTable, listOfAllTextLines:=lines)

        alerts.LowAlert.Should().HaveCount(expected:=8)
        alerts.LowAlert(index:=7).Start.Should().Be(expected:=New TimeOnly(hour:=7, minute:=0))
        alerts.LowAlert(index:=7).End.Should().Be(expected:=New TimeOnly(hour:=0, minute:=0))
    End Sub

    <Fact>
    Public Sub KnownLegacyHighAlertGridMatchesBaselineCells()
        Dim filePath As String = GetPdfFixturePath("Test09.pdf")
        RequirePdfFixture(filePath)
        Dim rowEdges As Double() = {435.6, 427.0, 418.3, 409.7, 401.0, 392.4, 383.8, 375.1, 367.2}
        Dim columnEdges As IReadOnlyList(Of Double) =
            {25.2, 57.3, 99.3, 132.1, 164.1, 219.6}
        Dim physical As StringTable =
            ExtractPdfPigGrid(filePath,
                              pageNumber:=1,
                              columnEdges,
                              rowEdges)
        Dim tables As Dictionary(Of String, StringTable) =
            LoadPdfTableBaseline(fileName:="Test09.pdf")
        Dim spire As StringTable =
            tables(key:="Start High").PdfTableToStringTable(tableHeader:="Start High")
        Dim reconstructed As New StringTable()
        reconstructed.Add(r:=New StringTable.Row(columns:=New List(Of String) From {
            "Start High Time (mg/dL)",
            "Alert On High",
            "Alert Before High",
            "Rise Alert Limit"}))

        Assert.Equal(expected:=spire.Rows.Count - 1,
                     actual:=physical.Rows.Count)
        Dim expected As IEnumerable(Of String)
        For index As Integer = 0 To physical.Rows.Count - 1
            Dim row As List(Of String) = physical.Rows(index).Columns
            Dim merged As String() =
                {$"{row(index:=0)} {row(index:=1)}".Trim(),
                    row(index:=2),
                    row(index:=3),
                    row(index:=4)}
            expected = spire.Rows(index:=index + 1).Columns.Select(selector:=AddressOf NormalizeBaselineCell)
            Assert.Equal(expected,
                         actual:=merged)
            reconstructed.Add(r:=New StringTable.Row(columns:=merged.ToList()))
        Next

        expected = {"0:00", "165", "", "x", "^^"}
        Assert.Equal(expected,
                     actual:=physical.Rows(index:=0).Columns)
        expected =
            {"2:00", "200", "", "x", "^^"}
        Assert.Equal(expected,
                     actual:=physical.Rows(index:=1).Columns)
        expected =
            {"14:00", "165", "", "x", "^^"}
        Assert.Equal(expected,
                     actual:=physical.Rows(index:=2).Columns)
        Dim alerts As New HighAlertsRecord(sTable:=reconstructed,
                                           listOfAllTextLines:=New List(Of String) From {
                                                "High Alerts On (Snooze 1:00)"})
        Assert.Equal(expected:=3,
                     actual:=alerts.HighAlert.Count)
        Dim selector As Func(Of HighAlertRecord, String) =
            Function(alert As HighAlertRecord)
                Return alert.HighLimit
            End Function
        expected = {"165", "200", "165"}
        Assert.Equal(expected,
                     actual:=alerts.HighAlert.Select(selector))
        Dim action As Action(Of HighAlertRecord) =
            Sub(alert As HighAlertRecord)
                Assert.Equal(expected:="False",
                             actual:=alert.AlertOnHigh)
                Assert.Equal(expected:="True",
                             actual:=alert.AlertBeforeHigh)
                Assert.Equal(expected:="^^",
                             actual:=alert.RaiseLimit)
            End Sub

        Assert.All(collection:=alerts.HighAlert, action)
    End Sub

End Class
