' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.IO
Imports CareLink
Imports FluentAssertions
Imports Xunit

<Collection("Sequential")>
Public Class LegacyPdfTests

    Public Shared ReadOnly Property PdfFiles As IEnumerable(Of Object())
        Get
            Return GetPdfFixtureRows(directoryPath:=GetTestDataPath(),
                                     searchPattern:="test??.pdf")
        End Get
    End Property

    <Theory>
    <MemberData(NameOf(PdfFiles))>
    Public Sub LegacyParserParsesFiles(pdfFilePath As String)
        RequirePdfFixture(filePath:=pdfFilePath)
        File.Exists(path:=pdfFilePath).Should().BeTrue(because:=$"The file {pdfFilePath} should exist in TestData.")

        Dim record As New PdfSettingsRecord()
        Dim pageText As String = ExtractPdfPigLayoutText(filePath:=pdfFilePath, startPageNumber:=0, endPageNumber:=1)
        Dim tables As Dictionary(Of String, StringTable) = ExtractPdfPigLegacyTables(filePath:=pdfFilePath)
        Using patient As New TestPatientScope(modelNumber:="MMT-1884")
            ParseLegacyTables(record, tables, pageText, strictErrors:=True)
        End Using

        ' Basic assertions to ensure parser produced a usable record
        Dim pdfPath As String = Path.GetFileName(path:=pdfFilePath)
        record.Should() _
              .NotBeNull(because:=$"Record should not be null after legacy parsing of {pdfPath}")
        record.IsValid.Should() _
                      .BeTrue(because:=$"Record should be marked valid for legacy PDF {pdfPath}")
        record.Basal.Should() _
                     .NotBeNull(because:=$"Basal section should be present for legacy PDF {pdfPath}")
#Disable Warning CA1861 ' Avoid constant arrays as arguments
        Assert.Equal(expected:={"Basal 1", "Basal 2", "Basal 3", "Basal 4", "Basal 5",
                                "Workday", "Day Off", "Sick Day"},
                     actual:=record.Basal.NamedBasal.Keys)
#Enable Warning CA1861 ' Avoid constant arrays as arguments
        Assert.Contains(collection:=record.Basal.NamedBasal.Values,
                        filter:=Function(pattern As NamedBasalRecord) pattern.Active AndAlso pattern.IsValid)
        record.Bolus.Should() _
                     .NotBeNull(because:=$"Bolus section should be present for legacy PDF {pdfPath}")
    End Sub

    <Fact>
    Public Sub LegacyParserRejectsMissingActiveBasal()
        Dim filePath As String = Path.Combine(GetTestDataPath(), "Test03.pdf")
        RequirePdfFixture(filePath)
        Dim pageText As String =
                ExtractPdfPigLayoutText(filePath,
                                        startPageNumber:=0,
                                        endPageNumber:=1).Replace(oldValue:="(active)",
                                                                  newValue:=String.Empty,
                                                                  ComparisonType)
        Dim tables As Dictionary(Of String, StringTable) =
            ExtractPdfPigLegacyTables(filePath)

        Dim record As New PdfSettingsRecord()
        Using patient As New TestPatientScope(modelNumber:="MMT-1812")
            Dim testCode As Action =
                Sub()
                    ParseLegacyTables(record,
                                      tables,
                                      pageText,
                                      strictErrors:=True)
                End Sub
            Assert.Throws(Of InvalidDataException)(testCode)
        End Using
        Assert.False(condition:=record.IsValid)
    End Sub

End Class
