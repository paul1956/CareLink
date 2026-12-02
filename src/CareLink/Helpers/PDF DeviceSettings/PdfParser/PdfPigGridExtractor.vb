' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.IO
Imports UglyToad.PdfPig
Imports UglyToad.PdfPig.Content

Friend Module PdfPigGridExtractor

    Private Function CellText(words As List(Of Word)) As String
        Dim lines As New List(Of List(Of Word))()
        Dim baseline As Double = Double.NaN

        Dim keySelector As Func(Of Word, Double) =
            Function(item As Word)
                Return item.BoundingBox.Bottom
            End Function
        For Each word As Word In words.OrderByDescending(keySelector:=keySelector)
            If lines.Count = 0 OrElse baseline - word.BoundingBox.Bottom > 3.0 Then
                lines.Add(item:=New List(Of Word)())
                baseline = word.BoundingBox.Bottom
            End If
            lines(index:=lines.Count - 1).Add(item:=word)
        Next
        Dim result As New List(Of String)()
        For Each line As List(Of Word) In lines
            Dim keySelector1 As Func(Of Word, Double) =
                Function(word As Word)
                    Return word.BoundingBox.Left
                End Function
            Dim ordered As IOrderedEnumerable(Of Word) =
                line.OrderBy(keySelector:=keySelector1)
            Dim selector As Func(Of Word, String) =
                Function(word As Word)
                    Return word.Text
                End Function
            result.Add(item:=String.Join(separator:=" ", values:=ordered.Select(selector)))
        Next
        Return String.Join(separator:=" ", values:=result)
    End Function

    Private Sub ValidateEdges(edges As IReadOnlyList(Of Double), increasing As Boolean, parameterName As String)
        ArgumentNullException.ThrowIfNull(argument:=edges, paramName:=parameterName)
        If edges.Count < 2 OrElse
           edges.Any(predicate:=Function(edge As Double) Not Double.IsFinite(d:=edge)) Then

            Throw New ArgumentException(message:="Grid boundaries must contain at least two finite values.",
                                        paramName:=parameterName)
        End If
        For index As Integer = 1 To edges.Count - 1
            If (increasing AndAlso edges(index) <= edges(index:=index - 1)) OrElse
               (Not increasing AndAlso edges(index) >= edges(index:=index - 1)) Then
                Throw New ArgumentException(message:="Grid boundaries must be strictly ordered.",
                                            paramName:=parameterName)
            End If
        Next
    End Sub

    Private Sub ValidateSpans(spans As IReadOnlyList(Of Integer()), rowCount As Integer, columnCount As Integer)
        If spans.Count <> rowCount Then
            Throw New ArgumentException(message:="Span rows must match the grid.", paramName:=NameOf(spans))
        End If
        For Each row As Integer() In spans
            If row Is Nothing OrElse row.Length <> columnCount Then
                Throw New ArgumentException(message:="Span columns must match the grid.", paramName:=NameOf(spans))
            End If
            Dim column As Integer = 0
            While column < columnCount
                Dim width As Integer = row(column)
                If width < 1 OrElse width > columnCount - column Then
                    Throw New ArgumentException(message:="Invalid horizontal span.", paramName:=NameOf(spans))
                End If
                For covered As Integer = column + 1 To column + width - 1
                    If row(covered) <> 0 Then
                        Throw New ArgumentException(message:="Overlapping horizontal spans.", paramName:=NameOf(spans))
                    End If
                Next
                column += width
            End While
        Next
    End Sub

    ''' <summary>
    '''  Reconstructs cells inside a known rectangular grid from PdfPig word positions.
    ''' </summary>
    ''' <param name="filePath">The PDF file to read.</param>
    ''' <param name="pageNumber">The zero-based page number.</param>
    ''' <param name="columnEdges">Column boundaries in increasing PDF x-coordinate order.</param>
    ''' <param name="rowEdges">Row boundaries in decreasing PDF y-coordinate order.</param>
    ''' <param name="spanWidths">Optional horizontal span widths per row; covered columns contain zero.</param>
    ''' <returns>A table containing every specified cell, including empty cells.</returns>
    ''' <remarks>
    '''  <para>
    '''   Callers must supply verified boundaries and spans. Text in a horizontal span is placed in its
    '''   first column; covered columns remain empty. Vertical spans are not supported.
    '''  </para>
    ''' </remarks>
    Friend Function ExtractPdfPigGrid(filePath As String,
                                      pageNumber As Integer,
                                      columnEdges As IReadOnlyList(Of Double),
                                      rowEdges As IReadOnlyList(Of Double),
                                      Optional spanWidths As IReadOnlyList(Of Integer()) = Nothing) As StringTable
        ArgumentException.ThrowIfNullOrWhiteSpace(argument:=filePath)
        ArgumentOutOfRangeException.ThrowIfNegative(value:=pageNumber)
        ValidateEdges(edges:=columnEdges, increasing:=True, parameterName:=NameOf(columnEdges))
        ValidateEdges(edges:=rowEdges, increasing:=False, parameterName:=NameOf(rowEdges))
        If spanWidths IsNot Nothing Then
            ValidateSpans(spans:=spanWidths,
                          rowCount:=rowEdges.Count - 1,
                          columnCount:=columnEdges.Count - 1)
        End If

        Using stream As FileStream = File.OpenRead(path:=filePath),
              document As PdfDocument = PdfDocument.Open(stream)
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(value:=pageNumber, other:=document.NumberOfPages)
            Dim page As Page = document.GetPage(pageNumber:=pageNumber + 1)
            Dim words As List(Of Word) = page.GetWords().ToList()
            Dim result As New StringTable()
            For rowIndex As Integer = 0 To rowEdges.Count - 2
                Dim columns As New List(Of String)()
                For columnIndex As Integer = 0 To columnEdges.Count - 2
                    Dim width As Integer =
                        If(spanWidths Is Nothing,
                           1,
                           spanWidths(index:=rowIndex)(columnIndex))
                    If width = 0 Then
                        columns.Add(item:=String.Empty)
                        Continue For
                    End If
                    Dim left As Double = columnEdges(index:=columnIndex)
                    Dim right As Double = columnEdges(index:=columnIndex + width)
                    Dim top As Double = rowEdges(index:=rowIndex)
                    Dim bottom As Double = rowEdges(index:=rowIndex + 1)
                    Dim cellWords As List(Of Word) = words.Where(
                        predicate:=Function(word As Word)
                                       Dim x As Double =
                                            (word.BoundingBox.Left + word.BoundingBox.Right) / 2
                                       Dim y As Double =
                                            (word.BoundingBox.Bottom + word.BoundingBox.Top) / 2
                                       Return x >= left AndAlso
                                              x < right AndAlso
                                              y <= top AndAlso
                                              y > bottom
                                   End Function).ToList()
                    Dim nonHorizontal As Boolean = cellWords.Any(
                        predicate:=Function(word As Word) word.TextOrientation <> TextOrientation.Horizontal)
                    If nonHorizontal Then
                        Throw New NotSupportedException(message:="Non-horizontal cell text is not supported.")
                    End If
                    columns.Add(item:=CellText(words:=cellWords))
                Next
                result.Add(r:=New StringTable.Row(columns))
            Next
            Return result
        End Using
    End Function

End Module
