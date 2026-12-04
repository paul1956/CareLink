' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.IO
Imports System.Text.Json
Imports CareLink
Imports Xunit

<Collection("Sequential")>
Public Class PdfBaselineTests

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
    <InlineData("TestDataV201.pdf")>
    <InlineData("TestDataV202.pdf")>
    Public Sub ProductionReaderMatchesRecordedSettings(fileName As String)
        Dim filePath As String = Path.Combine(GetTestDataPath(), fileName)
        RequirePdfFixture(filePath)
        Dim baselinePath As String = Path.Combine(GetTestDataPath(),
                                                  "PdfBaselines",
                                                  $"{Path.GetFileNameWithoutExtension(path:=fileName)}.json")

        Assert.True(condition:=File.Exists(path:=baselinePath), userMessage:=$"Missing baseline for {fileName}.")
        Dim model As String = If(fileName.StartsWith(value:="TestDataV2"), "MMT-8162", "MMT-1884")
        Using patient As New TestPatientScope(modelNumber:=model)
            Dim record As New PdfSettingsRecord(pdfFilePath:=filePath)
            Assert.True(condition:=record.IsValid, userMessage:=$"Failed to parse {fileName}.")
            Using expected As JsonDocument = JsonDocument.Parse(json:=File.ReadAllText(path:=baselinePath)),
                  actual As JsonDocument = JsonDocument.Parse(json:=record.ToJson())
                Dim differences As New List(Of String)()
                PdfPigLayoutTests.CompareElements(expected:=expected.RootElement,
                                                  actual:=actual.RootElement,
                                                  path:="$", differences)
                Assert.True(condition:=differences.Count = 0,
                            userMessage:=$"{fileName}: {String.Join(separator:=vbLf, values:=differences)}")
            End Using
        End Using
    End Sub

End Class
