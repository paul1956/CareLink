' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.IO
Imports System.Text
Imports UglyToad.PdfPig
Imports UglyToad.PdfPig.Content

Friend Module PdfPigLayoutExtractor

    Private Const BaselineTolerance As Double = 3.0
    Private Const ColumnGap As Double = 9.0
    Private Const ParagraphGap As Double = 26.0

    ''' <summary>
    '''  Reconstructs horizontal text lines from PdfPig word positions.
    ''' </summary>
    ''' <param name="filePath">The path of the PDF document.</param>
    ''' <param name="startPageNumber">The zero-based first page.</param>
    ''' <param name="endPageNumber">The zero-based inclusive last page.</param>
    ''' <returns>Visual lines in top-to-bottom order for each page.</returns>
    ''' <remarks>
    '''  <para>
    '''   This experimental layout is not a table extractor and must not be used for production parsing
    '''   until settings parity has been verified for the relevant report format.
    '''  </para>
    ''' </remarks>
    Friend Function ExtractPdfPigLayoutText(filePath As String,
                                            startPageNumber As Integer,
                                            endPageNumber As Integer) As String
        ArgumentException.ThrowIfNullOrWhiteSpace(argument:=filePath)
        ArgumentOutOfRangeException.ThrowIfNegative(value:=startPageNumber)
        ArgumentOutOfRangeException.ThrowIfLessThan(value:=endPageNumber,
                                                    other:=startPageNumber)

        Using stream As FileStream = File.OpenRead(path:=filePath),
              document As PdfDocument = PdfDocument.Open(stream)
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(value:=endPageNumber,
                                                                  other:=document.NumberOfPages)

            Dim text As New StringBuilder()
            For pageNumber As Integer = startPageNumber To endPageNumber
                Dim words As List(Of Word) =
                    document.GetPage(pageNumber:=pageNumber + 1).GetWords().ToList()

                Dim predicate As Func(Of Word, Boolean) =
                    Function(word As Word)
                        Return word.TextOrientation <> TextOrientation.Horizontal
                    End Function
                If words.Any(predicate) Then
                    Throw New NotSupportedException(
                        message:="Non-horizontal PDF text is not supported by this extractor.")
                End If
                Dim lines As New List(Of LayoutLine)()
                Dim orderedWords As IOrderedEnumerable(Of Word) =
                    words.OrderByDescending(keySelector:=Function(item As Word) item.BoundingBox.Bottom)
                For Each word As Word In orderedWords
                    Dim line As LayoutLine = lines.LastOrDefault()
                    If line Is Nothing OrElse line.Baseline - word.BoundingBox.Bottom > BaselineTolerance Then
                        line = New LayoutLine(baseline:=word.BoundingBox.Bottom)
                        lines.Add(item:=line)
                    End If
                    line.Words.Add(item:=word)
                Next

                Dim previousBaseline As Double = Double.NaN
                For Each line As LayoutLine In lines
                    If Not Double.IsNaN(d:=previousBaseline) AndAlso
                       previousBaseline - line.Baseline > ParagraphGap Then

                        text.Append(value:=CChar(vbLf))
                    End If
                    Dim previousRight As Double = Double.NaN
                    Dim orderedLine As IOrderedEnumerable(Of Word) =
                        line.Words.OrderBy(keySelector:=Function(item As Word) item.BoundingBox.Left)
                    For Each word As Word In orderedLine
                        If Not Double.IsNaN(d:=previousRight) Then
                            Dim value As String =
                                If(word.BoundingBox.Left - previousRight > ColumnGap,
                                   "  ",
                                   " ")
                            text.Append(value)
                        End If
                        text.Append(value:=word.Text)
                        previousRight = word.BoundingBox.Right
                    Next
                    text.Append(value:=CChar(vbLf))
                    previousBaseline = line.Baseline
                Next
            Next
            Return text.ToString()
        End Using
    End Function

    Private NotInheritable Class LayoutLine

        Friend Sub New(baseline As Double)
            Me.Baseline = baseline
        End Sub

        Friend ReadOnly Property Baseline As Double
        Friend ReadOnly Property Words As New List(Of Word)()
    End Class

End Module
