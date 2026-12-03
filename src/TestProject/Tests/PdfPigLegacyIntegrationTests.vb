' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.IO
Imports System.Text.Json
Imports CareLink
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
        Dim expectedTables As Dictionary(Of String, StringTable) = LoadPdfTableBaseline(fileName)
        Dim pigTables As Dictionary(Of String, StringTable) = ExtractPdfPigLegacyTables(filePath)
        Dim predicate As Func(Of String, Boolean) =
            Function(key As String) As Boolean
                Return key <> "Basal"
            End Function

        Dim keySelector As Func(Of String, String) =
                Function(key As String)
                    Return key
                End Function
        Dim expectedKeys As IEnumerable(Of String) =
            expectedTables.Keys.Where(predicate).OrderBy(keySelector)
        Assert.Equal(expected:=expectedKeys,
                     actual:=pigTables.Keys.OrderBy(keySelector))

        For Each entry As KeyValuePair(Of String, StringTable) In pigTables
            Dim reference As StringTable = expectedTables(entry.Key)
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
        Dim pigText As String = ExtractPdfPigLayoutText(filePath, startPageNumber:=0, endPageNumber:=1)
        Dim pigDevice As PdfDeviceInfo = GetDeviceFamilyAndModel(pageText:=pigText)
        Dim actual As New PdfSettingsRecord With {
            .DeviceFamily = pigDevice.Family,
            .DeviceModel = pigDevice.Model}
        Using patient As New TestPatientScope(modelNumber:="MMT-1884")
            ParseLegacyTables(record:=actual,
                              tables:=pigTables,
                              pageText:=pigText,
                              strictErrors:=True)
        End Using
        Assert.True(condition:=actual.IsValid)
        Dim baselinePath As String = Path.Combine(GetTestDataPath(),
                                                  "PdfBaselines",
                                                  $"{Path.GetFileNameWithoutExtension(path:=fileName)}.json")
        Using expected As JsonDocument = JsonDocument.Parse(json:=File.ReadAllText(path:=baselinePath)),
              result As JsonDocument = JsonDocument.Parse(json:=actual.ToJson())

            Dim differences As New List(Of String)()
            PdfPigLayoutTests.CompareElements(expected:=expected.RootElement, actual:=result.RootElement,
                                              path:="$", differences)
            Assert.True(condition:=differences.Count = 0,
                        userMessage:=$"{fileName}: {String.Join(separator:=vbLf, values:=differences)}")
        End Using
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
                testCode:=Sub() ParseLegacyTables(record,
                                                  tables,
                                                  pageText,
                                                  strictErrors:=True))
        End Using
        Assert.False(condition:=record.IsValid)
    End Sub

End Class
