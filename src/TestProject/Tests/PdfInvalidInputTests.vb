' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.IO
Imports CareLink
Imports UglyToad.PdfPig.Core
Imports UglyToad.PdfPig.Fonts.Standard14Fonts
Imports UglyToad.PdfPig.Writer
Imports Xunit

<Collection("Sequential")>
Public Class PdfInvalidInputTests

    Private Shared Sub AssertRejected(filePath As String)
        Using patient As New TestPatientScope(modelNumber:="MMT-1884")
            Dim record As New PdfSettingsRecord(pdfFilePath:=filePath)
            Assert.False(condition:=record.IsValid)
            Assert.False(condition:=String.IsNullOrWhiteSpace(value:=record.ParseError))
        End Using
    End Sub

    <Theory>
    <InlineData("Basal pattern settings")>
    <InlineData("Active insulin time")>
    <InlineData("Max bolus")>
    <InlineData("Carb ratio (g/U)")>
    <InlineData("Insulin sensitivity")>
    <InlineData("Blood Glucose Target Range")>
    <InlineData("Glucose settings - lows")>
    <InlineData("Glucose settings - highs")>
    <InlineData("Alert volume and mute")>
    Public Sub FlexReportWithMissingSectionIsRejected(section As String)
        Dim filePath As String = GetPdfFixturePath(fileName:="TestDataV201.pdf")
        RequirePdfFixture(filePath)
        Dim text As String = ExtractPdfPigLayoutText(filePath,
                                                     startPageNumber:=0,
                                                     endPageNumber:=1)
        ValidateFlexSections(pageText:=text)
        Dim incomplete As String = text.Replace(oldValue:=section,
                                                newValue:="Missing section",
                                                ComparisonType)
        Dim testCode As Action =
            Sub()
                ValidateFlexSections(pageText:=incomplete)
            End Sub
        Assert.Throws(Of InvalidDataException)(testCode)
    End Sub

    <Fact>
    Public Sub InvalidImportPreservesExistingReport()
        Dim testDirectory As String = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString(format:="N"))
        Directory.CreateDirectory(path:=testDirectory)
        Dim source As String = Path.Combine(testDirectory, "invalid.pdf")
        Dim destination As String = Path.Combine(testDirectory, "saved.pdf")
        Try
            File.WriteAllText(path:=source, contents:="Not a report")
            File.WriteAllText(path:=destination, contents:="Existing report")
            Using patient As New TestPatientScope(modelNumber:="MMT-1884")
                Dim confirm As Func(Of PdfSettingsRecord, Boolean) =
                    Function(report As PdfSettingsRecord)
                        Return True
                    End Function
                Dim testCode As Action =
                    Sub()
                        ImportSettingsReport(source,
                                             destination,
                                             confirmReport:=confirm)
                    End Sub
                Assert.Throws(Of InvalidDataException)(testCode)
            End Using
            Assert.Equal(expected:="Existing report",
                         actual:=File.ReadAllText(path:=destination))
            Assert.Equal(expected:=2,
                         actual:=Directory.GetFiles(path:=testDirectory).Length)
        Finally
            File.Delete(path:=source)
            File.Delete(path:=destination)
            Directory.Delete(path:=testDirectory)
        End Try
    End Sub

    <Fact>
    Public Sub MissingAndMalformedFilesAreRejected()
        Dim missing As String = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.pdf")
        AssertRejected(filePath:=missing)
        Dim filePath As String = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.pdf")
        Try
            File.WriteAllText(path:=filePath, contents:="This is not a PDF.")
            AssertRejected(filePath)
            Dim fixture As String = GetPdfFixturePath(fileName:="Test01.pdf")
            RequirePdfFixture(filePath:=fixture)
            Dim bytes As Byte() = File.ReadAllBytes(path:=fixture)
            File.WriteAllBytes(path:=filePath, bytes:=bytes.Take(count:=bytes.Length \ 2).ToArray())
            AssertRejected(filePath)
        Finally
            If File.Exists(path:=filePath) Then File.Delete(path:=filePath)
        End Try
    End Sub

    <Fact>
    Public Sub SettingsLikePdfWithoutLegacyTablesIsRejected()
        Dim filePath As String = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.pdf")
        Try
            Using builder As New PdfDocumentBuilder()
                Dim font As PdfDocumentBuilder.AddedFont =
                    builder.AddStandard14Font(type:=Standard14Font.Helvetica)
                Dim first As PdfPageBuilder = builder.AddPage(width:=600, height:=800)
                first.AddText(text:="Device Settings (1 of 2)", fontSize:=12,
                              position:=New PdfPoint(x:=40, y:=700), font)
                Dim second As PdfPageBuilder = builder.AddPage(width:=600, height:=800)
                second.AddText(text:="Data source(s) MiniMed 780G, MMT-1884", fontSize:=12,
                               position:=New PdfPoint(x:=40, y:=700), font)
                File.WriteAllBytes(path:=filePath, bytes:=builder.Build())
            End Using
            Dim text As String = ExtractPdfPigLayoutText(filePath,
                                                         startPageNumber:=0,
                                                         endPageNumber:=1)
            Assert.False(condition:=String.IsNullOrWhiteSpace(value:=GetDeviceFamilyAndModel(pageText:=text).Model))
            Using patient As New TestPatientScope(modelNumber:="MMT-1884")
                Dim testCode As Action =
                    Sub()
                        Parse(record:=New PdfSettingsRecord(), pdfFilePath:=filePath)
                    End Sub
                Assert.Throws(Of InvalidDataException)(testCode)
            End Using
            AssertRejected(filePath)
        Finally
            If File.Exists(path:=filePath) Then File.Delete(path:=filePath)
        End Try
    End Sub

    <Theory>
    <InlineData(1, "A different PDF document")>
    <InlineData(2, "A different PDF document")>
    <InlineData(2, "Device Settings MiniMed Flex")>
    Public Sub UnrelatedAndIncompletePdfReportsAreRejected(pageCount As Integer, text As String)
        Dim filePath As String = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.pdf")
        Try
            Using builder As New PdfDocumentBuilder()
                Dim font As PdfDocumentBuilder.AddedFont = builder.AddStandard14Font(type:=Standard14Font.Helvetica)
                For index As Integer = 1 To pageCount
                    Dim page As PdfPageBuilder = builder.AddPage(width:=600, height:=800)
                    page.AddText(text, fontSize:=12, position:=New PdfPoint(x:=40, y:=700), font)
                Next
                File.WriteAllBytes(path:=filePath, bytes:=builder.Build())
            End Using
            AssertRejected(filePath)
        Finally
            If File.Exists(path:=filePath) Then File.Delete(path:=filePath)
        End Try
    End Sub

End Class
