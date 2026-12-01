' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.IO
Imports CareLink
Imports FluentAssertions
Imports Spire.Pdf.Utilities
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
        Dim pageText As String = ExtractTextFromPage(filename:=pdfFilePath, startPageNumber:=0, endPageNumber:=1)
        Dim tables As Dictionary(Of String, PdfTable) =
            GetTableList(fileName:=pdfFilePath)
        Using patient As New TestPatientScope(modelNumber:="MMT-1884")
            ParseLegacy(record, tables, pageText)
        End Using

        ' Basic assertions to ensure parser produced a usable record
        Dim pdfPath As String = Path.GetFileName(path:=pdfFilePath)
        record.Should() _
              .NotBeNull(because:=$"Record should not be null after legacy parsing of {pdfPath}")
        record.IsValid.Should() _
                      .BeTrue(because:=$"Record should be marked valid for legacy PDF {pdfPath}")
        record.Basal.Should() _
                     .NotBeNull(because:=$"Basal section should be present for legacy PDF {pdfPath}")
        record.Bolus.Should() _
                     .NotBeNull(because:=$"Bolus section should be present for legacy PDF {pdfPath}")
    End Sub

End Class
