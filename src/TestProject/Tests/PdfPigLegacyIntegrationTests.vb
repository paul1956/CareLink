' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.IO
Imports CareLink
Imports Spire.Pdf.Utilities
Imports Xunit

<Collection("Sequential")>
Public Class PdfPigLegacyIntegrationTests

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
    Public Sub PdfPigLegacyTablesPreserveParsedRecords(fileName As String)
        Dim filePath As String = Path.Combine(GetTestDataPath(), fileName)
        RequirePdfFixture(filePath)
        Dim original As Dictionary(Of String, PdfTable) = GetTableList(fileName:=filePath)
        Dim expectedTables As New Dictionary(Of String, StringTable)(Comparer)
        For Each entry As KeyValuePair(Of String, PdfTable) In original
            expectedTables.Add(key:=entry.Key, value:=entry.Value.ExtractTableText())
        Next
        Dim pigTables As Dictionary(Of String, StringTable) = ExtractPdfPigLegacyTables(filePath)
        Dim expectedKeys As IEnumerable(Of String) = expectedTables.Keys.Where(
            predicate:=Function(key As String) key <> "Basal").OrderBy(keySelector:=Function(key As String) key)
        Assert.Equal(expected:=expectedKeys,
                     actual:=pigTables.Keys.OrderBy(keySelector:=Function(key As String) key))
        For Each entry As KeyValuePair(Of String, StringTable) In pigTables
            Dim reference As StringTable = expectedTables(key:=entry.Key)
            Assert.Equal(expected:=reference.Rows.Count,
                         actual:=entry.Value.Rows.Count)
            For index As Integer = 0 To reference.Rows.Count - 1
                Dim expectedCells As IEnumerable(Of String) = reference.Rows(index).Columns.Select(
                    selector:=Function(cell As String) String.Join(separator:=" ",
                                                                    value:=cell.Split(separator:=" "c, Options)))
                Assert.Equal(expected:=expectedCells,
                             actual:=entry.Value.Rows(index).Columns)
            Next
        Next
        Dim pageText As String = ExtractTextFromPage(filename:=filePath, startPageNumber:=0, endPageNumber:=1)
        Dim spireDevice As PdfDeviceInfo = GetDeviceFamilyAndModel(pageText)
        Dim expected As New PdfSettingsRecord With {
            .DeviceFamily = spireDevice.Family,
            .DeviceModel = spireDevice.Model}
        Dim pigText As String = ExtractPdfPigLayoutText(filePath, startPageNumber:=0, endPageNumber:=1)
        Dim pigDevice As PdfDeviceInfo = GetDeviceFamilyAndModel(pageText:=pigText)
        Dim actual As New PdfSettingsRecord With {
            .DeviceFamily = pigDevice.Family,
            .DeviceModel = pigDevice.Model}
        Using patient As New TestPatientScope(modelNumber:="MMT-1884")
            ParseLegacyTables(expected, expectedTables, pageText)
            ParseLegacyTables(actual, tables:=pigTables, pageText:=pigText, strictErrors:=True)
        End Using
        Assert.True(condition:=expected.IsValid)
        Assert.True(condition:=actual.IsValid)
        Assert.Equal(expected:=expected.ToJson(),
                     actual:=actual.ToJson())
    End Sub

    <Fact>
    Public Sub StrictLegacyParsingRejectsInvalidTableHeaders()
        Dim filePath As String = Path.Combine(GetTestDataPath(), "Test01.pdf")
        RequirePdfFixture(filePath)
        Dim tables As Dictionary(Of String, StringTable) = ExtractPdfPigLegacyTables(filePath)
        tables(key:="Bolus Wizard").Rows(index:=0).Columns(index:=0) = "Unexpected header"
        Dim pageText As String = ExtractPdfPigLayoutText(filePath, startPageNumber:=0, endPageNumber:=1)
        Dim record As New PdfSettingsRecord()
        Using patient As New TestPatientScope(modelNumber:="MMT-1884")
            Assert.Throws(Of InvalidDataException)(
                testCode:=Sub() ParseLegacyTables(record, tables, pageText, strictErrors:=True))
        End Using
        Assert.False(condition:=record.IsValid)
    End Sub

End Class
