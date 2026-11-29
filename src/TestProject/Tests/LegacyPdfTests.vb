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
            Dim path As String = GetTestDataPath()
            Dim files As String() = Directory.GetFiles(path, searchPattern:="test??.pdf")
            Array.Sort(array:=files)
            Dim selector As Func(Of String, Object()) =
                Function(f As String) As Object()
                    Return New Object() {f}
                End Function
            Return files.Select(selector)
        End Get
    End Property

    <Theory>
    <MemberData(NameOf(PdfFiles))>
    Public Sub LegacyParserParsesFiles(pdfFilePath As String)
        ' Keep same debugging guard as existing PdfTests
        File.Exists(path:=pdfFilePath).Should().BeTrue(because:=$"The file {pdfFilePath} should exist in TestData.")

        ' Detect V2 (Flex) by checking page 2 for known marker; skip if V2
        Dim page2Text As String = String.Empty
        Try
            page2Text = ExtractTextFromPage(filename:=pdfFilePath, startPageNumber:=1, endPageNumber:=1)
        Catch
        End Try

        If Not String.IsNullOrEmpty(value:=page2Text) AndAlso
            page2Text.Contains(value:="MiniMed Flex", ComparisonType) Then
            ' Skip V2 files - this test file set is intended for Legacy format only
            Return
        End If

        ' Create an empty record instance (avoid invoking file-based constructor)
        Dim record As New PdfSettingsRecord()

        ' Extract tables and text once and pass into the legacy parser
        Dim pageText As String = String.Empty
        Try
            pageText = ExtractTextFromPage(filename:=pdfFilePath, startPageNumber:=0, endPageNumber:=1)
        Catch
        End Try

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
        record.UserName.Should() _
                       .NotBeNullOrWhiteSpace(because:=$"UserName should be parsed for legacy PDF {pdfPath}")
        record.Basal.Should() _
                     .NotBeNull(because:=$"Basal section should be present for legacy PDF {pdfPath}")
        record.Bolus.Should() _
                     .NotBeNull(because:=$"Bolus section should be present for legacy PDF {pdfPath}")
    End Sub

End Class
