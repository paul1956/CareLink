' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.IO
Imports UglyToad.PdfPig
Imports UglyToad.PdfPig.Content
Imports UglyToad.PdfPig.Core
Imports UglyToad.PdfPig.Graphics

Friend Module PdfPigAlertGridDetector

    Private Const EdgeTolerance As Double = 1.5

    Private Function DetectKnownGrid(filePath As String,
                                         pageNumber As Integer,
                                         firstLabel As String,
                                         secondLabel As String,
                                         expectedColumns As Integer,
                                         Optional expectedRows As Integer = 8,
                                         Optional expectedTables As Integer = 1,
                                         Optional tableIndex As Integer = 0,
                                         Optional secondLabelColumn As Integer = 1,
                                         Optional headerIsData As Boolean = False) As StringTable
        ArgumentException.ThrowIfNullOrWhiteSpace(argument:=filePath)
        ArgumentOutOfRangeException.ThrowIfNegative(value:=pageNumber)
        Dim columnEdges As Double()
        Dim rowEdges As Double()
        Dim spans As New List(Of Integer())()
        Using stream As FileStream = File.OpenRead(path:=filePath),
              document As PdfDocument = PdfDocument.Open(stream)
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(value:=pageNumber,
                                                                  other:=document.NumberOfPages)
            Dim page As Page = document.GetPage(pageNumber:=pageNumber + 1)
            Dim rectangles As New List(Of PdfRectangle)()
            For Each drawing As PdfPath In page.Paths
                If Not drawing.IsClipping Then Continue For
                Dim bounds As PdfRectangle? = drawing.GetBoundingRectangle()
                If Not bounds.HasValue Then Continue For
                Dim rect As PdfRectangle = bounds.Value
                If rect.Width > 3 AndAlso rect.Width < 200 AndAlso rect.Height > 4 AndAlso rect.Height < 40 AndAlso
                   Not rectangles.Contains(item:=rect) Then
                    rectangles.Add(item:=rect)
                End If
            Next
            Dim words As List(Of Word) = page.GetWords().ToList()
            Dim matches As New List(Of List(Of PdfRectangle))()
            For Each word As Word In words.Where(predicate:=Function(item As Word) item.Text = firstLabel)
                Dim x As Double = (word.BoundingBox.Left + word.BoundingBox.Right) / 2
                Dim y As Double = (word.BoundingBox.Top + word.BoundingBox.Bottom) / 2

                Dim keySelector As Func(Of PdfRectangle, Double) =
                    Function(rect As PdfRectangle)
                        Return rect.Width * rect.Height
                    End Function

                Dim predicate As Func(Of PdfRectangle, Boolean) =
                    Function(rect As PdfRectangle)
                        Return x > rect.Left AndAlso x < rect.Right AndAlso
                               y > rect.Bottom AndAlso y < rect.Top
                    End Function

                Dim candidates As List(Of PdfRectangle) =
                    rectangles.Where(predicate).OrderBy(keySelector).ToList()
                If candidates.Count = 0 Then Continue For
                Dim header As List(Of PdfRectangle) = FindRow(rectangles, first:=candidates(index:=0))
                If header.Count <= secondLabelColumn Then Continue For
                Dim label As PdfRectangle = header(index:=secondLabelColumn)
                Dim predicate1 As Func(Of Word, Boolean) =
                    Function(item As Word)
                        Dim centerX As Double = (item.BoundingBox.Left + item.BoundingBox.Right) / 2
                        Dim centerY As Double = (item.BoundingBox.Top + item.BoundingBox.Bottom) / 2
                        Return item.Text = secondLabel AndAlso
                               centerX > label.Left AndAlso
                               centerX < label.Right AndAlso
                               centerY > label.Bottom AndAlso
                               centerY < label.Top
                    End Function

                If words.Any(predicate:=predicate1) Then
                    matches.Add(item:=header)
                End If
            Next
            If matches.Count <> expectedTables Then
                Throw New InvalidDataException(
                    message:=$"Expected {expectedTables} {firstLabel} {secondLabel} tables, found {matches.Count}.")
            End If
            Dim ordered As List(Of List(Of PdfRectangle)) = matches.
                OrderBy(keySelector:=Function(match As List(Of PdfRectangle)) match(index:=0).Left).ToList()

            Dim predicate2 As Func(Of List(Of PdfRectangle), Boolean) =
                Function(match As List(Of PdfRectangle))
                    Return Math.Abs(value:=match(index:=0).Top - ordered(index:=0)(index:=0).Top) > EdgeTolerance
                End Function

            If ordered.Any(predicate:=predicate2) Then
                Throw New InvalidDataException(message:="Table headers are not on the same row.")
            End If
            Dim cells As List(Of PdfRectangle) = ordered(index:=tableIndex)
            If cells.Count <> expectedColumns Then
                Throw New InvalidDataException(message:=$"Unexpected column count for {firstLabel} {secondLabel}.")
            End If
            Dim edges As New List(Of Double) From {cells(index:=0).Left - EdgeTolerance}
            For index As Integer = 0 To cells.Count - 2
                edges.Add(item:=(cells(index).Right + cells(index:=index + 1).Left) / 2)
            Next
            edges.Add(item:=cells(index:=cells.Count - 1).Right + EdgeTolerance)
            columnEdges = edges.ToArray()

            Dim rows As New List(Of PdfRectangle)()
            Dim previousBottom As Double = cells(index:=0).Bottom
            If headerIsData Then
                rows.Add(item:=cells(index:=0))
                spans.Add(item:=MapHorizontalSpans(header:=cells, row:=cells))
            End If
            Do While Not headerIsData
                Dim keySelector1 As Func(Of PdfRectangle, Double) =
                    Function(rect As PdfRectangle)
                        Return rect.Top
                    End Function
                Dim predicate3 As Func(Of PdfRectangle, Boolean) =
                    Function(rect As PdfRectangle)
                        Return Math.Abs(value:=rect.Left - cells(index:=0).Left) < EdgeTolerance AndAlso
                            rect.Top < previousBottom AndAlso
                            previousBottom - rect.Top < EdgeTolerance
                    End Function

                Dim rowCandidates As List(Of PdfRectangle) =
                    rectangles.Where(predicate:=predicate3).OrderByDescending(keySelector:=keySelector1).ToList()

                If rowCandidates.Count = 0 Then Exit Do
                If rowCandidates.Count <> 1 Then
                    Throw New InvalidDataException(message:="Ambiguous table row boundaries.")
                End If
                Dim row As List(Of PdfRectangle) = FindRow(rectangles, first:=rowCandidates(index:=0))
                spans.Add(item:=MapHorizontalSpans(header:=cells, row))
                rows.Add(item:=row(index:=0))
                previousBottom = row(index:=0).Bottom
            Loop
            If rows.Count <> expectedRows Then
                Throw New InvalidDataException(message:=$"Expected {expectedRows} data rows, found {rows.Count}.")
            End If
            Dim rowBoundaries As New List(Of Double) From {rows(index:=0).Top + (EdgeTolerance / 2)}
            For index As Integer = 0 To rows.Count - 2
                rowBoundaries.Add(item:=(rows(index).Bottom + rows(index + 1).Top) / 2)
            Next
            rowBoundaries.Add(item:=rows(index:=rows.Count - 1).Bottom - (EdgeTolerance / 2))
            rowEdges = rowBoundaries.ToArray()
        End Using
        Return ExtractPdfPigGrid(filePath, pageNumber, columnEdges, rowEdges, spanWidths:=spans)
    End Function

    Private Function FindRow(rectangles As List(Of PdfRectangle), first As PdfRectangle) As List(Of PdfRectangle)
        Dim result As New List(Of PdfRectangle) From {first}
        Do
            Dim previous As PdfRectangle = result(index:=result.Count - 1)
            Dim nextCells As List(Of PdfRectangle) = rectangles.Where(
                predicate:=Function(rect As PdfRectangle)
                               Return Math.Abs(rect.Top - first.Top) < EdgeTolerance AndAlso
                                      Math.Abs(rect.Bottom - first.Bottom) < EdgeTolerance AndAlso
                                      rect.Left >= previous.Right - 0.1 AndAlso
                                      rect.Left - previous.Right < EdgeTolerance
                           End Function).OrderBy(keySelector:=Function(rect As PdfRectangle) rect.Left).ToList()
            If nextCells.Count = 0 Then Exit Do
            If nextCells.Count > 1 Then
                Throw New InvalidDataException(message:="Ambiguous table column boundaries.")
            End If
            result.Add(item:=nextCells(index:=0))
        Loop
        Return result
    End Function

    ''' <summary>
    '''  Finds the physical grid for a legacy high- or low-alert table.
    ''' </summary>
    ''' <param name="filePath">The PDF file to read.</param>
    ''' <param name="pageNumber">The zero-based page number.</param>
    ''' <param name="alertKind">The expected header label, either <c>High</c> or <c>Low</c>.</param>
    ''' <returns>Physical data cells, including empty cells.</returns>
    ''' <remarks>
    '''  <para>
    '''   This experimental detector handles rectangular clipping paths in the fixture alert tables.
    '''   It supports horizontal data-cell spans but not vertical spans or arbitrary table layouts.
    '''  </para>
    ''' </remarks>
    Friend Function DetectAlertGrid(filePath As String, pageNumber As Integer, alertKind As String) As StringTable
        If alertKind <> "High" AndAlso alertKind <> "Low" Then
            Throw New ArgumentException(message:="Expected High or Low.", paramName:=NameOf(alertKind))
        End If
        Dim expectedColumns As Integer = If(alertKind = "High", 5, 6)
        Return DetectKnownGrid(filePath, pageNumber, firstLabel:="Start", secondLabel:=alertKind, expectedColumns)
    End Function

    ''' <summary>
    '''  Finds a legacy basal-rate grid by its left-to-right position among the three fixture grids.
    ''' </summary>
    ''' <param name="filePath">The PDF file to read.</param>
    ''' <param name="pageNumber">The zero-based page number.</param>
    ''' <param name="index">The zero-based position of the basal grid.</param>
    ''' <returns>Physical data cells, including empty cells.</returns>
    Friend Function DetectBasalScheduleGrid(filePath As String, pageNumber As Integer, index As Integer) As StringTable
        ArgumentOutOfRangeException.ThrowIfNegative(value:=index)
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(value:=index, other:=3)
        Return DetectKnownGrid(filePath, pageNumber, firstLabel:="Time", secondLabel:="U/Hr",
                               expectedColumns:=3, expectedRows:=30, expectedTables:=3, tableIndex:=index)
    End Function

    ''' <summary>
    '''  Finds a 24-hour basal total by its left-to-right position among the three fixture totals.
    ''' </summary>
    ''' <param name="filePath">The PDF file to read.</param>
    ''' <param name="pageNumber">The zero-based page number.</param>
    ''' <param name="index">The zero-based position of the total.</param>
    ''' <returns>One logical row in the format expected by the legacy parser.</returns>
    Friend Function DetectBasalTotal(filePath As String, pageNumber As Integer, index As Integer) As StringTable
        ArgumentOutOfRangeException.ThrowIfNegative(value:=index)
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(value:=index, other:=3)
        Dim physical As StringTable = DetectKnownGrid(filePath,
                                                      pageNumber,
                                                      firstLabel:="24-Hour",
                                                      secondLabel:="Total",
                                                      expectedColumns:=3,
                                                      expectedRows:=1,
                                                      expectedTables:=3,
                                                      tableIndex:=index,
                                                      secondLabelColumn:=0,
                                                      headerIsData:=True)
        Dim cells As List(Of String) = physical.Rows(index:=0).Columns
        If cells(index:=0) <> "24-Hour Total" OrElse String.IsNullOrWhiteSpace(value:=cells(index:=1)) Then
            Throw New InvalidDataException(message:="Unexpected basal total contents.")
        End If
        Dim result As New StringTable()
        result.Add(r:=New StringTable.Row(columns:=New List(Of String) From {
            $"24-Hour {cells(index:=1)} Total", cells(index:=2)}))
        Return result
    End Function

    ''' <summary>
    '''  Finds a legacy carbohydrate ratio, sensitivity, or glucose-target schedule grid.
    ''' </summary>
    ''' <param name="filePath">The PDF file to read.</param>
    ''' <param name="pageNumber">The zero-based page number.</param>
    ''' <param name="kind">The expected second header label.</param>
    ''' <returns>Physical data cells, including empty cells.</returns>
    Friend Function DetectBolusScheduleGrid(filePath As String, pageNumber As Integer, kind As String) As StringTable
        If kind <> "Ratio" AndAlso kind <> "Sensitivity" AndAlso kind <> "Low" Then
            Throw New ArgumentException(message:="Expected Ratio, Sensitivity, or Low.", paramName:=NameOf(kind))
        End If
        Dim expectedColumns As Integer = If(kind = "Low", 4, 3)
        Return DetectKnownGrid(filePath, pageNumber, firstLabel:="Time", secondLabel:=kind, expectedColumns)
    End Function

    Friend Function MapHorizontalSpans(header As IReadOnlyList(Of PdfRectangle),
                                       row As IReadOnlyList(Of PdfRectangle)) As Integer()
        ArgumentNullException.ThrowIfNull(argument:=header)
        ArgumentNullException.ThrowIfNull(argument:=row)
        If header.Count = 0 OrElse row.Count = 0 Then
            Throw New InvalidDataException(message:="Table rows cannot be empty.")
        End If
        Dim widths(header.Count - 1) As Integer
        Dim column As Integer = 0
        For Each cell As PdfRectangle In row
            If column >= header.Count OrElse Math.Abs(value:=cell.Left - header(index:=column).Left) > EdgeTolerance Then
                Throw New InvalidDataException(message:="The table row has misaligned columns.")
            End If
            Dim endColumn As Integer = column
            While endColumn < header.Count AndAlso cell.Right > header(index:=endColumn).Right + EdgeTolerance
                endColumn += 1
            End While
            If endColumn >= header.Count OrElse
               Math.Abs(value:=cell.Right - header(index:=endColumn).Right) > EdgeTolerance Then

                Throw New InvalidDataException(message:="The table row has an ambiguous cell span.")
            End If
            widths(column) = endColumn - column + 1
            column = endColumn + 1
        Next
        If column <> header.Count Then
            Throw New InvalidDataException(message:="The table row does not cover the header grid.")
        End If
        Return widths
    End Function

    ''' <summary>
    '''  Combines the time and value cells into the first logical column of legacy schedule and alert tables.
    ''' </summary>
    ''' <param name="physical">The physical grid.</param>
    ''' <returns>Data rows with the two leading cells combined.</returns>
    Friend Function MergeTimeAndValue(physical As StringTable) As StringTable
        ArgumentNullException.ThrowIfNull(argument:=physical)
        Dim result As New StringTable()
        For Each row As StringTable.Row In physical.Rows
            If row.Columns.Count < 2 Then
                Throw New InvalidDataException(message:="The table row has fewer than two physical cells.")
            End If
            Dim columns As New List(Of String) From {$"{row.Columns(index:=0)} {row.Columns(index:=1)}".Trim()}
            columns.AddRange(collection:=row.Columns.Skip(count:=2))
            result.Add(r:=New StringTable.Row(columns))
        Next
        Return result
    End Function

End Module
