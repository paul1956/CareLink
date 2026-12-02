' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.IO
Imports CareLink
Imports Spire.Pdf.Utilities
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
    Public Sub AutomaticallyDetectedAlertGridsMatchFreeSpire(fileName As String)
        Dim filePath As String = Path.Combine(GetTestDataPath(), fileName)
        RequirePdfFixture(filePath)
        Dim tables As Dictionary(Of String, PdfTable) = GetTableList(fileName:=filePath)
        For Each kind As String In {"High", "Low"}
            Dim physical As StringTable = DetectAlertGrid(filePath, pageNumber:=1, alertKind:=kind)
            Dim merged As StringTable = MergeTimeAndValue(physical)
            Dim spire As StringTable =
                tables(key:=$"Start {kind}").PdfTableToStringTable(tableHeader:=$"Start {kind}")
            Assert.Equal(expected:=spire.Rows.Count - 1,
                         actual:=merged.Rows.Count)
            For index As Integer = 0 To merged.Rows.Count - 1
                Dim selector As Func(Of String, String) =
                    Function(cell As String)
                        Return String.Join(separator:=" ",
                                           value:=cell.Split(separator:=" "c, Options))
                    End Function
                Dim expected As IEnumerable(Of String) =
                    spire.Rows(index:=index + 1).Columns.Select(
                    selector:=selector)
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
    Public Sub AutomaticallyDetectedBasalScheduleGridsMatchFreeSpire(fileName As String)
        Dim filePath As String = Path.Combine(GetTestDataPath(), fileName)
        RequirePdfFixture(filePath)
        Dim tables As Dictionary(Of String, PdfTable) = GetTableList(fileName:=filePath)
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
            Dim selector As Func(Of String, String) =
                Function(cell As String)
                    Return String.Join(separator:=" ",
                                       value:=cell.Split(separator:=" "c, Options))
                End Function
            Assert.Equal(expected:=spireTotal.Rows(index:=0).Columns.Select(
                selector:=selector),
                actual:=total.Rows(index:=0).Columns)
            Assert.Equal(expected:=spire.Rows.Count - 1,
                         actual:=merged.Rows.Count)
            For rowIndex As Integer = 0 To merged.Rows.Count - 1
                Dim selector1 As Func(Of String, String) =
                    Function(cell As String)
                        Return String.Join(separator:=" ",
                                           value:=cell.Split(separator:=" "c, Options))
                    End Function
                Dim expected As IEnumerable(Of String) =
                    spire.Rows(index:=rowIndex + 1).Columns.Select(selector:=selector1)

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

            Dim selector2 As Func(Of BasalRateRecord, TimeOnly) =
                Function(rate As BasalRateRecord)
                    Return rate.Time
                End Function
            Assert.Equal(expected:=expectedRecord.BasalRates.Select(selector:=selector2),
                         actual:=actualRecord.BasalRates.Select(selector:=selector2))

            Dim selector3 As Func(Of BasalRateRecord, Double) =
                Function(rate As BasalRateRecord)
                    Return rate.UnitsPerHr
                End Function
            Assert.Equal(expected:=expectedRecord.BasalRates.Select(selector:=selector3),
                         actual:=actualRecord.BasalRates.Select(selector:=selector3))
        Next
        Assert.Throws(Of ArgumentOutOfRangeException)(
            testCode:=Sub() DetectBasalScheduleGrid(filePath, pageNumber:=0, index:=3))
        Assert.Throws(Of ArgumentOutOfRangeException)(
            testCode:=Sub() DetectBasalTotal(filePath, pageNumber:=0, index:=-1))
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
    Public Sub AutomaticallyDetectedBolusScheduleGridsMatchFreeSpire(fileName As String)
        Dim filePath As String = Path.Combine(GetTestDataPath(), fileName)
        RequirePdfFixture(filePath)
        Dim tables As Dictionary(Of String, PdfTable) = GetTableList(fileName:=filePath)
        For Each kind As String In {"Ratio", "Sensitivity", "Low"}
            Dim physical As StringTable = DetectBolusScheduleGrid(filePath, pageNumber:=0, kind)
            Dim merged As StringTable = MergeTimeAndValue(physical)
            Dim spire As StringTable = tables(key:=$"Time {kind}").PdfTableToStringTable(tableHeader:=$"Time {kind}")
            Assert.Equal(expected:=spire.Rows.Count - 1,
                         actual:=merged.Rows.Count)
            For index As Integer = 0 To merged.Rows.Count - 1
                Dim selector As Func(Of String, String) =
                    Function(cell As String)
                        Return String.Join(separator:=" ",
                                           value:=cell.Split(separator:=" "c, Options))
                    End Function
                Dim expected As IEnumerable(Of String) =
                    spire.Rows(index:=index + 1).Columns.Select(selector:=selector)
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
    Public Sub AutomaticallyDetectedPresetGridsMatchFreeSpire(fileName As String)
        Dim filePath As String = Path.Combine(GetTestDataPath(), fileName)
        RequirePdfFixture(filePath)
        Dim tables As Dictionary(Of String, PdfTable) = GetTableList(fileName:=filePath)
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
                    Dim expected As IEnumerable(Of String) = spire.Rows(index:=rowIndex + 1).Columns.Select(
                        selector:=Function(cell As String)
                                      Return String.Join(separator:=" ",
                                                         value:=cell.Split(separator:=" "c, Options))
                                  End Function)
                    Assert.Equal(expected:=expected,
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
    Public Sub AutomaticallyDetectedReminderGridsMatchFreeSpire(fileName As String)
        Dim filePath As String = Path.Combine(GetTestDataPath(), fileName)
        RequirePdfFixture(filePath)
        Dim tables As Dictionary(Of String, PdfTable) = GetTableList(fileName:=filePath)
        For Each kind As String In {"Start", "Time"}
            Dim physical As StringTable = DetectReminderGrid(filePath, pageNumber:=1, kind)
            Dim merged As StringTable = MergeTimeAndValue(physical)
            Dim spire As StringTable = tables(key:=$"Name {kind}").PdfTableToStringTable(tableHeader:=$"Name {kind}")
            Assert.Equal(expected:=spire.Rows.Count - 1,
                         actual:=merged.Rows.Count)
            For index As Integer = 0 To merged.Rows.Count - 1
                Dim selector As Func(Of String, String) =
                    Function(cell As String)
                        Return String.Join(separator:=" ",
                                           value:=cell.Split(separator:=" "c, Options))
                    End Function

                Dim expected As IEnumerable(Of String) =
                    spire.Rows(index:=index + 1).Columns.Select(selector)
                Assert.Equal(expected:=expected,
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
    Public Sub DetectedSettingsBlocksMatchFreeSpire(fileName As String)
        Dim filePath As String = Path.Combine(GetTestDataPath(), fileName)
        RequirePdfFixture(filePath)
        Dim tables As Dictionary(Of String, PdfTable) = GetTableList(fileName:=filePath)
        For Each kind As String In {"Bolus Wizard", "Easy Bolus", "Low Reservoir", "Block Mode"}
            Dim pageNumber As Integer = If(kind = "Bolus Wizard" OrElse kind = "Easy Bolus", 0, 1)
            Dim actual As StringTable = DetectSettingsBlock(filePath, pageNumber, kind)
            Dim expected As StringTable = tables(key:=kind).PdfTableToStringTable(tableHeader:=kind)
            Assert.Equal(expected:=expected.Rows.Count,
                         actual:=actual.Rows.Count)
            For index As Integer = 0 To expected.Rows.Count - 1
                Dim cells As IEnumerable(Of String) = expected.Rows(index).Columns.Select(
                    selector:=Function(cell As String) String.Join(separator:=" ",
                                                                    value:=cell.Split(separator:=" "c, Options)))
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
                Dim cells As IEnumerable(Of String) = expected.Rows(index).Columns.Select(
                    selector:=Function(cell As String) String.Join(separator:=" ",
                                                                    value:=cell.Split(separator:=" "c, Options)))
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

#Disable Warning CA1861 ' Avoid constant arrays as arguments
            Dim table As StringTable =
                ExtractPdfPigGrid(filePath,
                                  pageNumber:=0,
                                  columnEdges:={0.0, 100.0, 200.0, 300.0},
                                  rowEdges:={360.0, 320.0, 270.0})
            Assert.Equal(expected:=2,
                         actual:=table.Rows.Count)
            Assert.Equal(expected:={"first continuation", "inside", "last"},
                         actual:=table.Rows(index:=0).Columns)
            Assert.Equal(expected:={"lower", "", ""},
                         actual:=table.Rows(index:=1).Columns)
#Enable Warning CA1861 ' Avoid constant arrays as arguments
            Dim header As PdfRectangle() = {
                New PdfRectangle(x1:=0.0, y1:=360.0, x2:=100.0, y2:=370.0),
                New PdfRectangle(x1:=100.0, y1:=360.0, x2:=200.0, y2:=370.0),
                New PdfRectangle(x1:=200.0, y1:=360.0, x2:=300.0, y2:=370.0)}
            Dim physicalRow As PdfRectangle() = {
                New PdfRectangle(x1:=0.0, y1:=320.0, x2:=200.0, y2:=360.0),
                New PdfRectangle(x1:=200.0, y1:=320.0, x2:=300.0, y2:=360.0)}
            Dim widths As Integer() = MapHorizontalSpans(header, row:=physicalRow)
#Disable Warning CA1861 ' Avoid constant arrays as arguments
            Dim merged As StringTable =
                ExtractPdfPigGrid(filePath,
                                  pageNumber:=0,
                                  columnEdges:={0.0, 100.0, 200.0, 300.0},
                                  rowEdges:={360.0, 320.0, 270.0},
                                  spanWidths:=New List(Of Integer()) From {widths, New Integer() {1, 1, 1}})
            Assert.Equal(expected:={"first inside continuation", "", "last"},
                         actual:=merged.Rows(index:=0).Columns)
            Assert.Equal(expected:={"lower", "", ""},
                         actual:=merged.Rows(index:=1).Columns)
            Assert.Throws(Of ArgumentException)(testCode:=Sub()
                                                              ExtractPdfPigGrid(filePath,
                                                                                pageNumber:=0,
                                                                                columnEdges:={0.0, 0.0},
                                                                                rowEdges:={360.0, 320.0})
                                                          End Sub)
            Assert.Throws(Of ArgumentException)(testCode:=Sub()
                                                              ExtractPdfPigGrid(filePath,
                                                                                pageNumber:=0,
                                                                                columnEdges:={0.0, 100.0},
                                                                                rowEdges:={320.0, 360.0})
                                                          End Sub)
            Assert.Throws(Of ArgumentException)(testCode:=Sub()
                                                              ExtractPdfPigGrid(filePath,
                                                                                pageNumber:=0,
                                                                                columnEdges:={0.0, 100.0, 200.0},
                                                                                rowEdges:={360.0, 320.0},
                                                                                spanWidths:=New List(Of Integer()) From {New Integer() {2, 1}})
                                                          End Sub)
#Enable Warning CA1861 ' Avoid constant arrays as arguments
            Assert.Throws(Of InvalidDataException)(testCode:=Sub()
                                                                 DetectAlertGrid(filePath,
                                                                                 pageNumber:=0,
                                                                                 alertKind:="High")
                                                             End Sub)
            Assert.Throws(Of InvalidDataException)(testCode:=Sub()
                                                                 DetectBasalScheduleGrid(filePath,
                                                                                         pageNumber:=0,
                                                                                         index:=0)
                                                             End Sub)
            Assert.Throws(Of InvalidDataException)(testCode:=Sub()
                                                                 DetectBasalTotal(filePath,
                                                                                 pageNumber:=0,
                                                                                 index:=0)
                                                             End Sub)
            Assert.Throws(Of ArgumentException)(testCode:=Sub()
                                                              DetectBolusScheduleGrid(filePath,
                                                                                      pageNumber:=0,
                                                                                      kind:="Unknown")
                                                          End Sub)
            Assert.Null([object]:=DetectSensorBlock(filePath,
                                                    pageNumber:=0,
                                                    kind:="Auto Calibration",
                                                    allowAbsent:=True))
            Assert.Throws(Of InvalidDataException)(testCode:=Sub()
                                                                 DetectSensorBlock(filePath,
                                                                                   pageNumber:=0,
                                                                                   kind:="SmartGuard",
                                                                                   allowAbsent:=True)
                                                             End Sub)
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
#Disable Warning CA1861 ' Avoid constant arrays as arguments
        Assert.Equal(expected:={2, 0, 1},
                     actual:=MapHorizontalSpans(header, row:=merged))
#Enable Warning CA1861 ' Avoid constant arrays as arguments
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
    Public Sub KnownLegacyHighAlertGridMatchesFreeSpireCells()
        Dim filePath As String = Path.Combine(GetTestDataPath(), "Test09.pdf")
        RequirePdfFixture(filePath)
        Dim rowEdges As Double() = {435.6, 427.0, 418.3, 409.7, 401.0, 392.4, 383.8, 375.1, 367.2}
#Disable Warning CA1861 ' Avoid constant arrays as arguments
        Dim physical As StringTable =
            ExtractPdfPigGrid(filePath,
                              pageNumber:=1,
                              columnEdges:={25.2, 57.3, 99.3, 132.1, 164.1, 219.6},
                              rowEdges)
#Enable Warning CA1861 ' Avoid constant arrays as arguments
        Dim tables As Dictionary(Of String, PdfTable) = GetTableList(fileName:=filePath)
        Dim spire As StringTable = tables(key:="Start High").PdfTableToStringTable(tableHeader:="Start High")
        Dim reconstructed As New StringTable()
        reconstructed.Add(r:=New StringTable.Row(columns:=New List(Of String) From {
            "Start High Time (mg/dL)",
            "Alert On High",
            "Alert Before High",
            "Rise Alert Limit"}))

        Assert.Equal(expected:=spire.Rows.Count - 1,
                     actual:=physical.Rows.Count)
        For index As Integer = 0 To physical.Rows.Count - 1
            Dim row As List(Of String) = physical.Rows(index).Columns
            Dim merged As String() =
                {$"{row(index:=0)} {row(index:=1)}".Trim(),
                    row(index:=2),
                    row(index:=3),
                    row(index:=4)}
            Dim expected As IEnumerable(Of String) = spire.Rows(index:=index + 1).Columns.Select(
                selector:=Function(cell As String) String.Join(separator:=" ",
                                                               value:=cell.Split(separator:=" "c, Options)))
            Assert.Equal(expected,
                         actual:=merged)
            reconstructed.Add(r:=New StringTable.Row(columns:=merged.ToList()))
        Next
#Disable Warning CA1861 ' Avoid constant arrays as arguments
        Assert.Equal(expected:={"0:00", "165", "", "x", "^^"},
                     actual:=physical.Rows(index:=0).Columns)
        Assert.Equal(expected:={"2:00", "200", "", "x", "^^"},
                     actual:=physical.Rows(index:=1).Columns)
        Assert.Equal(expected:={"14:00", "165", "", "x", "^^"},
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
        Assert.Equal(expected:={"165", "200", "165"},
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

        Assert.All(collection:=alerts.HighAlert,
                   action:=action)
    End Sub

#Enable Warning CA1861 ' Avoid constant arrays as arguments

End Class
