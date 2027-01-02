' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.IO
Imports System.Text.RegularExpressions
Imports CareLink
Imports FluentAssertions
Imports Xunit

<Collection("Sequential")>
Public Class PdfTests

    ''' <summary>
    '''  Gets PDF fixtures from the anonymized and local-only directories.
    ''' </summary>
    ''' <returns>
    '''  An enumerable of object arrays, each containing the file path
    '''  of a PDF file.
    ''' </returns>
    Public Shared ReadOnly Property PdfFiles As IEnumerable(Of Object())
        Get
            Return GetPdfFixtureRowsFromFixtureDirectories(searchPattern:="test*.pdf")
        End Get
    End Property

    ''' <summary>
    '''  Gets PDF V2 fixtures from the anonymized and local-only directories.
    ''' </summary>
    ''' <returns>
    '''  An enumerable of object arrays, each containing the file path
    '''  of a PDF V2 file.
    ''' </returns>
    Public Shared ReadOnly Property PdfV2Files As IEnumerable(Of Object())
        Get
            Return GetPdfFixtureRowsFromFixtureDirectories(searchPattern:="testDataV2*.pdf")
        End Get
    End Property

    Private Shared Function LoadPdfForPatient(pdfFilePath As String, modelNumber As String) As PdfSettingsRecord
        Using patient As New TestPatientScope(modelNumber)
            Return New PdfSettingsRecord(pdfFilePath)
        End Using
    End Function

    <Theory>
    <InlineData("TestDataV201.pdf")>
    <InlineData("TestDataV202.pdf")>
    Public Sub NumberedFlexFilesAreIncludedInBothDataSources(fileName As String)
        Dim expected As String = GetPdfFixturePath(fileName)
        RequirePdfFixture(filePath:=expected)
        Dim selector As Func(Of Object(), String) =
            Function(row As Object()) As String
                Return DirectCast(row(0), String)
            End Function
        PdfFiles.Select(selector).Should().Contain(expected)
        PdfV2Files.Select(selector).Should().Contain(expected)
    End Sub

    <Theory>
    <MemberData(NameOf(PdfFiles))>
    Public Sub PdfFilesHaveContent(pdfFilePath As String)
        RequirePdfFixture(filePath:=pdfFilePath)
        Dim path As String = IO.Path.GetFileName(path:=pdfFilePath)
        Dim because As String = $"File {path} should exist in the TestData directory."
        File.Exists(path:=pdfFilePath).Should().BeTrue(because)
        Dim pageText As String = ExtractPdfPigLayoutText(filePath:=pdfFilePath, startPageNumber:=0, endPageNumber:=1)
        Dim isFlex As Boolean = pageText.Contains(value:="MiniMed Flex", ComparisonType)
        Dim modelNumber As String =
            If(isFlex,
               "MMT-8162",
               "MMT-1884")
        Dim currentPdf As PdfSettingsRecord = LoadPdfForPatient(pdfFilePath, modelNumber)
        because = $"The PDF settings record for {path} should  not be null after loading the file."
        currentPdf.Should().NotBeNull(because)
        because = $"The PDF settings record for {path} should be valid after loading the file."
        currentPdf.IsValid().Should().BeTrue(because)
        currentPdf.IsFlex.Should().Be(expected:=isFlex,
                                      because:="the fixture should match the user's pump family")

        ' Ensure some key sections were parsed
        currentPdf.IsValid().Should().BeTrue(because)
        currentPdf.Basal.Should().NotBeNull(because)
        currentPdf.Bolus.Should().NotBeNull(because)
    End Sub

    <Fact>
    Public Sub NewFlexReportParsesSuccessfully()
        Dim pdfFilePath As String = GetPdfFixturePath("Test14.pdf")
        RequirePdfFixture(filePath:=pdfFilePath)
        Dim record As New PdfSettingsRecord()
        Using patient As New TestPatientScope(modelNumber:="MMT-8162")
            Parse(record, pdfFilePath)
        End Using
        record.IsValid.Should().BeTrue()
        record.IsFlex.Should().BeTrue()
        record.Reminders.LowPumpBattery.Duration.Should().Be(expected:=TimeSpan.FromHours(value:=10))
        record.Reminders.LowPumpBattery.IsLessThan.Should().BeTrue()
        record.AppSettings.TherapyTime.Should().Be(expected:="Pacific Standard")
        record.About.Model.Should().NotBeNull()
        record.About.Model.ModelNumber.Should().Be(expected:=record.DeviceModel)
        record.About.Model.ModelName.Should().Be(expected:="MiniMed Flex 2")
        Dim pageText As String = ExtractPdfPigLayoutText(filePath:=pdfFilePath, startPageNumber:=0, endPageNumber:=1)
        Dim modelRow As Match = Regex.Match(input:=pageText,
                                            pattern:="MMT-8162 {2,}MiniMed Flex 2 {2,}(\S+)")
        modelRow.Success.Should().BeTrue()
        String.Equals(a:=record.About.Model.SerialNumber,
                      b:=modelRow.Groups(groupnum:=1).Value,
                      comparisonType:=StringComparison.Ordinal).Should().BeTrue()
    End Sub

    <Theory>
    <MemberData(NameOf(PdfV2Files))>
    Public Sub PdfV2FilesHaveContent(pdfFilePath As String)
        RequirePdfFixture(filePath:=pdfFilePath)
        Dim path As String = IO.Path.GetFileName(path:=pdfFilePath)
        Dim because As String = $"File {path} should exist in the TestData directory."
        File.Exists(path:=pdfFilePath).Should().BeTrue(because)
        Dim currentPdf As PdfSettingsRecord = LoadPdfForPatient(pdfFilePath,
                                                                modelNumber:="MMT-8162")
        because = $"The PDF settings record for {path} should  not be null after loading the file."
        currentPdf.Should().NotBeNull(because)
        currentPdf.IsValid().Should().BeTrue(because)

        ' Ensure some key sections were parsed
        because = $"The PDF record for {path} should be valid after loading the file."
        currentPdf.IsValid().Should().BeTrue(because)

        because = $"The basal record for {path} should be valid after loading the file."
        currentPdf.Basal.Should().NotBeNull(because)

        because = $"The bolus record for {path} should be valid after loading the file."
        currentPdf.Bolus.Should().NotBeNull(because)

        because = $"The this test should only the Flex base Version 2 PDF Files."
        currentPdf.IsFlex.Should().BeTrue(because)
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
    <InlineData("TestDataV201.pdf")>
    <InlineData("TestDataV202.pdf")>
    Public Sub RequiredPdfFixtureExists(fileName As String)
        Dim path As String = GetPdfFixturePath(fileName)
        File.Exists(path).Should().BeTrue(because:=$"the required fixture {fileName} must be present")
    End Sub

End Class
