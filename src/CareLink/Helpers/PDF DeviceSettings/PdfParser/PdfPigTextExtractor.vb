' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.IO
Imports System.Text
Imports UglyToad.PdfPig
Imports UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor

Friend Module PdfPigTextExtractor

    ''' <summary>
    '''  Extracts text in PDF content order from an inclusive, zero-based range of pages.
    ''' </summary>
    ''' <param name="path">The path of the PDF document.</param>
    ''' <param name="startPageNumber">The zero-based first page.</param>
    ''' <param name="endPageNumber">The zero-based last page.</param>
    ''' <returns>The extracted pages in order, each followed by a line break.</returns>
    ''' <remarks>
    '''  <para>
    '''   This experimental extraction does not reconstruct table cells or guarantee visual reading order.
    '''   It must not be used as input to the settings parsers until their layout requirements are met.
    '''  </para>
    ''' </remarks>
    Friend Function ExtractPdfPigContentOrderText(path As String,
                                                  startPageNumber As Integer,
                                                  endPageNumber As Integer) As String
        ArgumentException.ThrowIfNullOrWhiteSpace(argument:=path)
        ArgumentOutOfRangeException.ThrowIfNegative(value:=startPageNumber)
        ArgumentOutOfRangeException.ThrowIfLessThan(value:=endPageNumber,
                                                    other:=startPageNumber)

        Using stream As FileStream = File.OpenRead(path),
              document As PdfDocument = PdfDocument.Open(stream)
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(value:=endPageNumber,
                                                                  other:=document.NumberOfPages)

            Dim text As New StringBuilder()
            For pageNumber As Integer = startPageNumber To endPageNumber
                Dim page As UglyToad.PdfPig.Content.Page =
                    document.GetPage(pageNumber:=pageNumber + 1)
                Dim pageText As String =
                    ContentOrderTextExtractor.GetText(page, addDoubleNewline:=False)
                text.Append(value:=pageText).Append(value:=CChar(vbLf))
            Next
            Return text.ToString()
        End Using
    End Function

End Module
