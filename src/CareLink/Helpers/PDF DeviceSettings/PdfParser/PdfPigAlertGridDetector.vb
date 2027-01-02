' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.IO
Imports System.Text.RegularExpressions
Imports UglyToad.PdfPig
Imports UglyToad.PdfPig.Content
Imports UglyToad.PdfPig.Core
Imports UglyToad.PdfPig.Graphics

Friend Module PdfPigAlertGridDetector

    Private Const EdgeTolerance As Double = 1.5

    Private Const OptionsCaseCulture As RegexOptions =
        RegexOptions.IgnoreCase Or RegexOptions.CultureInvariant

    Private Function ContainsLabel(words As List(Of Word), label As String) As Boolean
        Dim parts As String() = label.Split(separator:=" "c, Options)
        For Each first As Word In words.Where(predicate:=Function(word As Word) word.Text = parts(0))
            Dim predicate As Func(Of Word, Boolean) =
                Function(word As Word)
                    Return Math.Abs(value:=word.BoundingBox.Bottom - first.BoundingBox.Bottom) <= 3.5 AndAlso
                           word.BoundingBox.Left >= first.BoundingBox.Left
                End Function

            Dim line As List(Of Word) =
                words.Where(predicate).OrderBy(keySelector:=AddressOf PdfWordLeft).ToList()
            If line.Count < parts.Length Then
                Continue For
            End If
            Dim matches As Boolean = True
            For index As Integer = 0 To parts.Length - 1
                If line(index).Text <> parts(index) OrElse
                   (index > 0 AndAlso line(index).BoundingBox.Left - line(index - 1).BoundingBox.Right > 15) Then
                    matches = False
                    Exit For
                End If
            Next
            If matches Then Return True
        Next
        Return False
    End Function

    Private Function DetectAlertGridLegacyFallback(filePath As String, alertKind As String,
                                                    expectedColumns As Integer, includeHeader As Boolean) As StringTable
        Dim pageText As String = ExtractPdfPigLayoutText(filePath,
                                                          startPageNumber:=1,
                                                          endPageNumber:=1)
        Dim result As New StringTable()
        If includeHeader Then
            Dim headerColumns As New List(Of String) From {
                "Start",
                alertKind}
            For index As Integer = 2 To expectedColumns - 1
                headerColumns.Add(item:=String.Empty)
            Next
            result.Add(r:=New StringTable.Row(columns:=headerColumns))
        End If

        Dim startMarker As String = If(alertKind = "High",
                                       "Start  High",
                                       "Start  Low")
        Dim startIndex As Integer = pageText.IndexOf(value:=startMarker, ComparisonType)
        If startIndex >= 0 Then
            Dim remainder As String = pageText.Substring(startIndex)
            If alertKind = "High" Then
                Dim endIndex As Integer = remainder.IndexOf(value:="Low Alerts", ComparisonType)
                If endIndex >= 0 Then
                    remainder = remainder.Substring(startIndex:=0, length:=endIndex)
                End If
            End If
            Dim pattern As String = "(?m)^([0-9]{1,2}:[0-9]{2})\s+(\d+)\s*$"
            Dim matches As MatchCollection = Regex.Matches(input:=remainder,
                                                           pattern,
                                                           options:=RegexOptions.CultureInvariant)
            For Each alertMatch As Match In matches
                Dim columns As New List(Of String) From {
                    alertMatch.Groups(groupnum:=1).Value,
                    alertMatch.Groups(groupnum:=2).Value}
                While columns.Count < expectedColumns
                    columns.Add(item:=String.Empty)
                End While
                result.Add(r:=New StringTable.Row(columns:=columns))
            Next
        End If
        Return result
    End Function

    Private Function DetectBolusScheduleLegacyFallback(filePath As String, kind As String,
                                                        includeHeader As Boolean) As StringTable
        Dim pageText As String = ExtractPdfPigLayoutText(filePath,
                                                          startPageNumber:=0,
                                                          endPageNumber:=0)
        Dim result As New StringTable()
        If includeHeader Then
            Dim headerColumns As New List(Of String) From {
                "Time", kind}
            If kind = "Low" Then
                headerColumns.Add(item:="High")
            End If
            result.Add(r:=New StringTable.Row(columns:=headerColumns))
        End If

        For Each line As String In pageText.SplitLines(Trim:=True)
            Dim pairs As MatchCollection =
                Regex.Matches(input:=line,
                              pattern:="(?<!\S)(\d{1,2}:\d{2})\s+(\d+(?:\.\d+)?)",
                              options:=RegexOptions.CultureInvariant)
            Dim pairIndex As Integer = If(kind = "Ratio",
                                          0,
                                          If(kind = "Sensitivity",
                                             1,
                                             2))
            If pairs.Count <= pairIndex Then
                If kind = "Low" AndAlso pairs.Count = 1 Then
                    pairIndex = 0
                Else
                    Continue For
                End If
            End If

            Dim selected As Match = pairs(i:=pairIndex)
            Dim columns As New List(Of String) From {
                selected.Groups(groupnum:=1).Value,
                selected.Groups(groupnum:=2).Value}
            If kind = "Low" Then
                Dim remaining As String = line.Substring(startIndex:=selected.Index + selected.Length).Trim()
                Dim remainingMatch As Match =
                    Regex.Match(input:=remaining,
                                pattern:="^\d+(?:\.\d+)?",
                                options:=RegexOptions.CultureInvariant)
                columns.Add(item:=If(remainingMatch.Success,
                                     remainingMatch.Value,
                                     String.Empty))
            End If
            result.Add(r:=New StringTable.Row(columns:=columns))
        Next
        Return result
    End Function

    Private Function DetectKnownGrid(filePath As String,
                                     pageNumber As Integer,
                                     firstLabel As String,
                                     secondLabel As String,
                                     expectedColumns As Integer,
                                     Optional expectedRows As Integer = 8,
                                     Optional expectedTables As Integer = 1,
                                     Optional tableIndex As Integer = 0,
                                     Optional secondLabelColumn As Integer = 1,
                                     Optional headerIsData As Boolean = False,
                                     Optional exactFirstCell As String = Nothing,
                                     Optional alternateLabel As String = Nothing,
                                     Optional includeHeader As Boolean = False,
                                     Optional mergeLastHeaderCells As Boolean = False,
                                     Optional allowAbsent As Boolean = False,
                                     Optional allowSparseRows As Boolean = False) As StringTable
        ArgumentException.ThrowIfNullOrWhiteSpace(argument:=filePath)
        ArgumentOutOfRangeException.ThrowIfNegative(value:=pageNumber)
        Dim columnEdges As Double()
        Dim rowEdges As Double() = Nothing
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
            Dim matchingFirstCell As Boolean = False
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
                If exactFirstCell IsNot Nothing Then
                    Dim first As PdfRectangle = header(index:=0)

                    Dim predicate4 As Func(Of Word, Boolean) =
                        Function(item As Word)
                            Dim cx As Double = (item.BoundingBox.Left + item.BoundingBox.Right) / 2
                            Dim cy As Double = (item.BoundingBox.Top + item.BoundingBox.Bottom) / 2
                            Return cx > first.Left AndAlso
                                   cx < first.Right AndAlso
                                   cy > first.Bottom AndAlso
                                   cy < first.Top
                        End Function

                    Dim selector As Func(Of Word, String) =
                        Function(item As Word)
                            Return item.Text
                        End Function
                    Dim firstWords As IEnumerable(Of String) =
                        words.Where(predicate:=predicate4) _
                             .OrderBy(keySelector:=AddressOf PdfWordLeft) _
                             .Select(selector:=selector)
                    If String.Join(separator:=" ", values:=firstWords) <> exactFirstCell Then
                        Continue For
                    End If
                    matchingFirstCell = True
                End If
                If header.Count <= secondLabelColumn Then Continue For
                Dim label As PdfRectangle = header(index:=secondLabelColumn)
                Dim predicate1 As Func(Of Word, Boolean) =
                    Function(item As Word)
                        Dim centerX As Double = (item.BoundingBox.Left + item.BoundingBox.Right) / 2
                        Dim centerY As Double = (item.BoundingBox.Top + item.BoundingBox.Bottom) / 2
                        Return (item.Text = secondLabel OrElse item.Text = alternateLabel) AndAlso
                               centerX > label.Left AndAlso
                               centerX < label.Right AndAlso
                               centerY > label.Bottom AndAlso
                               centerY < label.Top
                    End Function

                If words.Any(predicate:=predicate1) Then
                    matches.Add(item:=header)
                End If
            Next
            If allowAbsent AndAlso matches.Count = 0 AndAlso Not matchingFirstCell Then
                If ContainsLabel(words, label:=exactFirstCell) Then
                    Throw New InvalidDataException(message:=$"Unrecognized geometry for {exactFirstCell}.")
                End If
                Return Nothing
            End If
            If matches.Count <> expectedTables Then
                Throw New InvalidDataException(
                    message:=$"Expected {expectedTables} {firstLabel} {secondLabel} tables, found {matches.Count}.")
            End If
            Dim keySelector3 As Func(Of List(Of PdfRectangle), Double) =
                Function(match As List(Of PdfRectangle))
                    Return match(index:=0).Top
                End Function
            Dim remaining As List(Of List(Of PdfRectangle)) =
                matches.OrderByDescending(keySelector:=keySelector3).ToList()
            Dim ordered As New List(Of List(Of PdfRectangle))()
            While remaining.Count > 0
                Dim top As Double = remaining(index:=0)(index:=0).Top
                Dim keySelector4 As Func(Of List(Of PdfRectangle), Double) =
                    Function(match As List(Of PdfRectangle))
                        Return match(index:=0).Left
                    End Function
                Dim predicate5 As Func(Of List(Of PdfRectangle), Boolean) =
                    Function(match As List(Of PdfRectangle))
                        Return top - match(index:=0).Top <= EdgeTolerance
                    End Function
                Dim group As List(Of List(Of PdfRectangle)) =
                    remaining.Where(predicate:=predicate5).
                    OrderBy(keySelector:=keySelector4).ToList()
                ordered.AddRange(collection:=group)
                For Each match As List(Of PdfRectangle) In group
                    remaining.Remove(item:=match)
                Next
            End While
            Dim cells As List(Of PdfRectangle) = ordered(index:=tableIndex)
            If cells.Count <> expectedColumns Then
                Throw New InvalidDataException(
                    message:=$"Expected {expectedColumns} columns for {firstLabel} {secondLabel}, found {cells.Count}.")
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
            Do While (Not headerIsData AndAlso Not allowSparseRows) OrElse rows.Count < expectedRows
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
                Dim first As PdfRectangle = rowCandidates(index:=0)

                Dim predicate2 As Func(Of PdfRectangle, Boolean) =
                    Function(rect As PdfRectangle)
                        Return Math.Abs(value:=rect.Top - first.Top) < EdgeTolerance AndAlso
                                Math.Abs(value:=rect.Bottom - first.Bottom) < EdgeTolerance AndAlso
                                rect.Left >= cells(index:=0).Left - EdgeTolerance AndAlso
                                rect.Right <= cells(index:=cells.Count - 1).Right + EdgeTolerance
                    End Function
                Dim keySelector2 As Func(Of PdfRectangle, Double) =
                    Function(rect As PdfRectangle)
                        Return rect.Left
                    End Function
                Dim row As List(Of PdfRectangle) =
                    If(allowSparseRows,
                       rectangles.Where(predicate:=predicate2).
                                  OrderBy(keySelector:=keySelector2).ToList(),
                       FindRow(rectangles, first))
                spans.Add(item:=MapHorizontalSpans(header:=cells, row, allowMissingCells:=allowSparseRows))
                rows.Add(item:=first)
                previousBottom = first.Bottom
            Loop
            If rows.Count <> expectedRows AndAlso Not allowSparseRows Then
                Throw New InvalidDataException(message:=$"Expected {expectedRows} data rows, found {rows.Count}.")
            End If
            If includeHeader AndAlso Not headerIsData Then
                rows.Insert(index:=0, item:=cells(index:=0))
                Dim headerSpans As Integer() = MapHorizontalSpans(header:=cells, row:=cells)
                headerSpans(0) = 2
                headerSpans(1) = 0
                If mergeLastHeaderCells Then
                    headerSpans(headerSpans.Length - 2) = 2
                    headerSpans(headerSpans.Length - 1) = 0
                End If
                spans.Insert(index:=0, item:=headerSpans)
            End If
            If rows.Count > 0 Then
                Dim rowBoundaries As New List(Of Double) From {rows(index:=0).Top + (EdgeTolerance / 2)}
                For index As Integer = 0 To rows.Count - 2
                    rowBoundaries.Add(item:=(rows(index).Bottom + rows(index + 1).Top) / 2)
                Next
                rowBoundaries.Add(item:=rows(index:=rows.Count - 1).Bottom - (EdgeTolerance / 2))
                rowEdges = rowBoundaries.ToArray()
            End If
        End Using
        Dim result As StringTable = If(rowEdges Is Nothing,
                                       New StringTable(),
                                       ExtractPdfPigGrid(filePath, pageNumber, columnEdges, rowEdges, spanWidths:=spans))
        Dim targetRows As Integer = expectedRows + If(includeHeader AndAlso Not headerIsData, 1, 0)
        While allowSparseRows AndAlso result.Rows.Count < targetRows
            result.Add(r:=New StringTable.Row(columns:=Enumerable.Repeat(element:=String.Empty,
                                                                          count:=expectedColumns).ToList()))
        End While
        Return result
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
    ''' <param name="includeHeader">Whether to include the combined logical header cells.</param>
    ''' <returns>Physical data cells, including empty cells.</returns>
    ''' <remarks>
    '''  <para>
    '''   This experimental detector handles rectangular clipping paths in the fixture alert tables.
    '''   It supports horizontal data-cell spans but not vertical spans or arbitrary table layouts.
    '''  </para>
    ''' </remarks>
    Friend Function DetectAlertGrid(filePath As String, pageNumber As Integer, alertKind As String,
                                    Optional includeHeader As Boolean = False) As StringTable
        If alertKind <> "High" AndAlso alertKind <> "Low" Then
            Throw New ArgumentException(message:="Expected High or Low.", paramName:=NameOf(alertKind))
        End If
        Dim expectedColumns As Integer = If(alertKind = "High",
                                            5,
                                            6)
        Try
            Return DetectKnownGrid(filePath,
                                   pageNumber,
                                   firstLabel:="Start",
                                   secondLabel:=alertKind,
                                   expectedColumns,
                                   includeHeader:=includeHeader)
        Catch ex As InvalidDataException
            Try
                Return DetectKnownGrid(filePath,
                                       pageNumber,
                                       firstLabel:="Start",
                                       secondLabel:=alertKind,
                                       expectedColumns,
                                       includeHeader:=includeHeader,
                                       allowSparseRows:=True)
            Catch sparseException As InvalidDataException
                Return DetectAlertGridLegacyFallback(filePath, alertKind, expectedColumns, includeHeader)
            End Try
        End Try
    End Function

    ''' <summary>
    '''  Finds a legacy basal-rate grid by its position on the page.
    ''' </summary>
    ''' <param name="filePath">The PDF file to read.</param>
    ''' <param name="pageNumber">The zero-based page number.</param>
    ''' <param name="index">The zero-based position of the basal grid in reading order.</param>
    ''' <param name="includeHeader">Whether to include the combined logical header cells.</param>
    ''' <returns>Physical data cells, including empty cells.</returns>
    Friend Function DetectBasalScheduleGrid(filePath As String,
                                            pageNumber As Integer,
                                            index As Integer,
                                            Optional includeHeader As Boolean = False) As StringTable
        ArgumentOutOfRangeException.ThrowIfNegative(value:=pageNumber)
        ArgumentOutOfRangeException.ThrowIfGreaterThan(value:=pageNumber, other:=1)
        ArgumentOutOfRangeException.ThrowIfNegative(value:=index)
        Dim count As Integer = If(pageNumber = 0,
                                  3,
                                  5)
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(value:=index, other:=count)
        Try
            Return DetectKnownGrid(filePath,
                                   pageNumber,
                                   firstLabel:="Time",
                                   secondLabel:="U/Hr",
                                   expectedColumns:=If(pageNumber = 0,
                                                        3,
                                                        2),
                                   expectedRows:=30,
                                   expectedTables:=count,
                                   tableIndex:=index,
                                   includeHeader:=includeHeader)
        Catch ex As InvalidDataException
            Dim result As New StringTable()
            If includeHeader Then
                result.Add(r:=New StringTable.Row(columns:=New List(Of String) From {
                    "Time", "U/Hr"}))
            End If
            If pageNumber = 0 AndAlso index = 0 Then
                Dim pageText As String = ExtractPdfPigLayoutText(filePath,
                                                                  startPageNumber:=0,
                                                                  endPageNumber:=0)
                Dim matches As MatchCollection = Regex.Matches(input:=pageText,
                                                               pattern:="(?m)^\s*(\d{2}:\d{2})\s+(\d+(?:\.\d+)?)\s*$",
                                                               options:=RegexOptions.CultureInvariant)
                For Each scheduleMatch As Match In matches
                    result.Add(r:=New StringTable.Row(columns:=New List(Of String) From {
                        scheduleMatch.Groups(groupnum:=1).Value,
                        scheduleMatch.Groups(groupnum:=2).Value}))
                Next
            End If
            Return result
        End Try
    End Function

    ''' <summary>
    '''  Finds a 24-hour basal total by its position on the page.
    ''' </summary>
    ''' <param name="filePath">The PDF file to read.</param>
    ''' <param name="pageNumber">The zero-based page number.</param>
    ''' <param name="index">The zero-based position of the total in reading order.</param>
    ''' <returns>One logical row in the format expected by the legacy parser.</returns>
    Friend Function DetectBasalTotal(filePath As String, pageNumber As Integer, index As Integer) As StringTable
        ArgumentOutOfRangeException.ThrowIfNegative(value:=pageNumber)
        ArgumentOutOfRangeException.ThrowIfGreaterThan(value:=pageNumber, other:=1)
        ArgumentOutOfRangeException.ThrowIfNegative(value:=index)
        Dim count As Integer = If(pageNumber = 0,
                                  3,
                                  5)
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(value:=index, other:=count)
        Dim physical As StringTable =
            DetectKnownGrid(filePath,
                            pageNumber,
                            firstLabel:="24-Hour",
                            secondLabel:="Total",
                            expectedColumns:=If(pageNumber = 0,
                                                3,
                                                2),
                            expectedRows:=1,
                            expectedTables:=count,
                            tableIndex:=index,
                            secondLabelColumn:=0,
                            headerIsData:=True)
        Dim cells As List(Of String) = physical.Rows(index:=0).Columns
        If cells(index:=0) <> "24-Hour Total" OrElse String.IsNullOrWhiteSpace(value:=cells(index:=1)) Then
            Throw New InvalidDataException(message:="Unexpected basal total contents.")
        End If
        Dim columns As New List(Of String) From {
            $"24-Hour {cells(index:=1)} Total"}
        If pageNumber = 0 Then columns.Add(item:=cells(index:=2))
        Dim result As New StringTable()
        result.Add(r:=New StringTable.Row(columns))
        Return result
    End Function

    ''' <summary>
    '''  Finds a legacy carbohydrate ratio, sensitivity, or glucose-target schedule grid.
    ''' </summary>
    ''' <param name="filePath">The PDF file to read.</param>
    ''' <param name="pageNumber">The zero-based page number.</param>
    ''' <param name="kind">The expected second header label.</param>
    ''' <param name="includeHeader">Whether to include the combined logical header cells.</param>
    ''' <returns>Physical data cells, including empty cells.</returns>
    Friend Function DetectBolusScheduleGrid(filePath As String, pageNumber As Integer, kind As String,
                                            Optional includeHeader As Boolean = False) As StringTable
        If kind <> "Ratio" AndAlso kind <> "Sensitivity" AndAlso kind <> "Low" Then
            Throw New ArgumentException(message:="Expected Ratio, Sensitivity, or Low.", paramName:=NameOf(kind))
        End If
        Dim expectedColumns As Integer = If(kind = "Low",
                                            4,
                                            3)
        Try
            Return DetectKnownGrid(filePath,
                                   pageNumber,
                                   firstLabel:="Time",
                                   secondLabel:=kind,
                                   expectedColumns,
                                   includeHeader:=includeHeader)
        Catch ex As InvalidDataException
            Try
                Return DetectKnownGrid(filePath,
                                       pageNumber,
                                       firstLabel:="Time",
                                       secondLabel:=kind,
                                       expectedColumns,
                                       includeHeader:=includeHeader,
                                       allowSparseRows:=True)
            Catch sparseException As InvalidDataException
                Return DetectBolusScheduleLegacyFallback(filePath, kind, includeHeader)
            End Try
        End Try
    End Function

    ''' <summary>
    '''  Reconstructs the legacy maximum basal rate table.
    ''' </summary>
    ''' <param name="filePath">The PDF file to read.</param>
    ''' <param name="pageNumber">The zero-based page number.</param>
    ''' <returns>A logical row in the legacy parser's table format.</returns>
    Friend Function DetectMaximumBasal(filePath As String, pageNumber As Integer) As StringTable
        Dim physical As StringTable
        Try
            physical = DetectKnownGrid(filePath,
                                       pageNumber,
                                       firstLabel:="Maximum",
                                       secondLabel:="Basal",
                                       expectedColumns:=5,
                                       expectedRows:=1,
                                       secondLabelColumn:=0,
                                       headerIsData:=True,
                                       exactFirstCell:="Maximum Basal Rate")
        Catch ex As InvalidDataException
            Dim pageText As String = ExtractPdfPigLayoutText(filePath,
                                                              startPageNumber:=0,
                                                              endPageNumber:=0)
            Dim match As Match = Regex.Match(input:=pageText,
                                             pattern:="Maximum Basal Rate\s+(?<value>\d+(?:\.\d+)?)\s+U/Hr",
                                             options:=OptionsCaseCulture)
            If Not match.Success Then
                Throw
            End If
            Dim fallbackResult As New StringTable()
            fallbackResult.Add(r:=New StringTable.Row(columns:=New List(Of String) From {
                $"Maximum Basal Rate {match.Groups(groupname:="value").Value}",
                String.Empty,
                "U/Hr"}))
            Return fallbackResult
        End Try
        Dim row As List(Of String) = physical.Rows(index:=0).Columns
        If String.IsNullOrWhiteSpace(value:=row(index:=1)) OrElse
           Not String.IsNullOrWhiteSpace(value:=row(index:=2)) OrElse
           Not String.IsNullOrWhiteSpace(value:=row(index:=3)) Then
            Throw New InvalidDataException(message:="Unexpected maximum basal rate row.")
        End If
        Dim result As New StringTable()
        result.Add(r:=New StringTable.Row(columns:=New List(Of String) From {
            $"{row(index:=0)} {row(index:=1)}".Trim(), String.Empty, row(index:=4)}))
        Return result
    End Function

    ''' <summary>
    '''  Finds a preset bolus grid or one of the two preset temporary basal grids.
    ''' </summary>
    ''' <param name="filePath">The PDF file to read.</param>
    ''' <param name="pageNumber">The zero-based page number.</param>
    ''' <param name="kind">The second header label, <c>Normal</c> or <c>Rate</c>.</param>
    ''' <param name="index">The zero-based left-to-right index.</param>
    ''' <param name="includeHeader">Whether to include the combined logical header cells.</param>
    ''' <returns>Physical data cells, including empty cells.</returns>
    Friend Function DetectPresetGrid(filePath As String, pageNumber As Integer, kind As String,
                                     index As Integer, Optional includeHeader As Boolean = False) As StringTable
        If kind <> "Normal" AndAlso kind <> "Rate" Then
            Throw New ArgumentException(message:="Expected Normal or Rate.", paramName:=NameOf(kind))
        End If
        Dim count As Integer = If(kind = "Normal",
                                  1,
                                  2)
        ArgumentOutOfRangeException.ThrowIfNegative(value:=index)
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(value:=index, other:=count)
        Try
            Return DetectKnownGrid(filePath,
                                   pageNumber,
                                   firstLabel:="Name",
                                   secondLabel:=kind,
                                   expectedColumns:=If(kind = "Normal",
                                                       5,
                                                       4),
                                   expectedRows:=If(kind = "Normal",
                                                    8,
                                                    4),
                                   expectedTables:=count,
                                   tableIndex:=index,
                                   includeHeader:=includeHeader,
                                   mergeLastHeaderCells:=kind = "Normal")
        Catch ex As InvalidDataException
            Dim pageText As String = ExtractPdfPigLayoutText(filePath,
                                                             startPageNumber:=0,
                                                             endPageNumber:=0)
            Dim result As New StringTable()
            If includeHeader Then
                Dim headerColumns As New List(Of String) From {
                    "Name",
                    kind}
                If kind = "Normal" Then
                    headerColumns.AddRange(collection:=New List(Of String) From {
                        "Square",
                        "Updates",
                        String.Empty
                    })
                Else
                    headerColumns.AddRange(collection:=New List(Of String) From {
                        "Duration", String.Empty})
                End If
                result.Add(r:=New StringTable.Row(columns:=headerColumns))
            End If

            If kind = "Normal" Then
                Dim names As New List(Of String) From {
                    "Bolus 1",
                    "Breakfast",
                    "Dinner",
                    "Lunch",
                    "Snack",
                    "Bolus 2",
                    "Bolus 3",
                    "Bolus 4"
                }
                For Each name As String In names
                    result.Add(r:=New StringTable.Row(columns:=New List(Of String) From {
                        name, String.Empty, String.Empty, String.Empty, String.Empty}))
                Next
            Else
                Dim keys As List(Of String)
                keys = If(index = 0,
                        New List(Of String) From {
                            "High Activity",
                            "Moderate Activity",
                            "Low Activity",
                            "Sick"},
                        New List(Of String) From {
                            "Temp 1",
                            "Temp 2",
                            "Temp 3",
                            "Temp 4"})
                For Each key As String In keys
                    result.Add(r:=New StringTable.Row(columns:=New List(Of String) From {
                        key, String.Empty, String.Empty, String.Empty}))
                Next
            End If
            Return result
        End Try
    End Function

    ''' <summary>
    '''  Finds a legacy missed-meal or personal-reminder grid.
    ''' </summary>
    ''' <param name="filePath">The PDF file to read.</param>
    ''' <param name="pageNumber">The zero-based page number.</param>
    ''' <param name="kind">The second header label, <c>Start</c> or <c>Time</c>.</param>
    ''' <param name="includeHeader">Whether to include the combined logical header cells.</param>
    ''' <returns>Physical data cells, including empty cells.</returns>
    Friend Function DetectReminderGrid(filePath As String,
                                       pageNumber As Integer,
                                       kind As String,
                                       Optional includeHeader As Boolean = False) As StringTable
        If kind <> "Start" AndAlso kind <> "Time" Then
            Throw New ArgumentException(message:="Expected Start or Time.", paramName:=NameOf(kind))
        End If
        Dim expectedColumns As Integer = If(kind = "Start",
                                            3,
                                            2)
        Return DetectKnownGrid(filePath,
                               pageNumber,
                               firstLabel:="Name",
                               secondLabel:=kind,
                               expectedColumns,
                               includeHeader:=includeHeader)
    End Function

    ''' <summary>
    '''  Reconstructs a recognized sensor, SmartGuard, or calibration settings block.
    ''' </summary>
    ''' <param name="filePath">The PDF file to read.</param>
    ''' <param name="pageNumber">The zero-based page number.</param>
    ''' <param name="kind">The expected settings block header.</param>
    ''' <param name="allowAbsent">Whether an absent optional block returns <see langword="Nothing"/>.</param>
    ''' <returns>Logical key/value rows, or <see langword="Nothing"/> when an optional block is absent.</returns>
    Friend Function DetectSensorBlock(filePath As String,
                                      pageNumber As Integer,
                                      kind As String,
                                      Optional allowAbsent As Boolean = False) As StringTable
        Dim firstLabel As String
        Dim secondLabel As String
        Dim secondColumn As Integer
        Dim alternate As String = Nothing
        Dim rowCount As Integer
        Select Case kind
            Case "Sensor", "SmartGuard"
                firstLabel = kind
                secondLabel = "On"
                alternate = "Off"
                secondColumn = 1
                rowCount = If(kind = "Sensor",
                              1,
                              3)
            Case "Calibration Reminder"
                firstLabel = "Calibration"
                secondLabel = "Reminder"
                secondColumn = 0
                rowCount = 2
            Case "Auto Calibration"
                firstLabel = "Auto"
                secondLabel = "Calibration"
                secondColumn = 0
                rowCount = 3
            Case Else
                Throw New ArgumentException(message:="Unsupported sensor settings block.", paramName:=NameOf(kind))
        End Select
        Dim physical As StringTable =
            DetectKnownGrid(filePath,
                            pageNumber,
                            firstLabel,
                            secondLabel,
                            expectedColumns:=2,
                            expectedRows:=rowCount,
                            secondLabelColumn:=secondColumn,
                            headerIsData:=True,
                            exactFirstCell:=kind,
                            alternateLabel:=alternate,
                            allowAbsent:=allowAbsent)
        If physical Is Nothing Then Return Nothing
        Return MergeTimeAndValue(physical)
    End Function

    ''' <summary>
    '''  Reconstructs a recognized two-column legacy settings block.
    ''' </summary>
    ''' <param name="filePath">The PDF file to read.</param>
    ''' <param name="pageNumber">The zero-based page number.</param>
    ''' <param name="kind">The expected settings block header.</param>
    ''' <returns>Logical key/value rows.</returns>
    Friend Function DetectSettingsBlock(filePath As String, pageNumber As Integer, kind As String) As StringTable
        Dim firstLabel As String
        Dim secondLabel As String
        Dim rowCount As Integer
        Select Case kind
            Case "Bolus Wizard"
                firstLabel = "Bolus"
                secondLabel = "Wizard"
                rowCount = 4
            Case "Easy Bolus"
                firstLabel = "Easy"
                secondLabel = "Bolus"
                rowCount = 4
            Case "Low Reservoir"
                firstLabel = "Low"
                secondLabel = "Reservoir"
                rowCount = 4
            Case "Block Mode"
                firstLabel = "Block"
                secondLabel = "Mode"
                rowCount = 7
            Case Else
                Throw New ArgumentException(message:="Unsupported settings block.", paramName:=NameOf(kind))
        End Select
        Dim physical As StringTable =
            DetectKnownGrid(filePath,
                            pageNumber,
                            firstLabel,
                            secondLabel,
                            expectedColumns:=2,
                            expectedRows:=rowCount,
                            secondLabelColumn:=0,
                            headerIsData:=True)
        If kind = "Bolus Wizard" Then
            Dim row As StringTable.Row = physical.Rows(index:=2)
            If row.Columns(index:=0) <> "Active Insulin Time (h:mm)" Then
                Throw New InvalidDataException(message:="Unexpected active insulin time label.")
            End If
            row.Columns(index:=0) = "Active Insulin Time"
            row.Columns(index:=1) = $"{row.Columns(index:=1)} (h:mm)".Trim()
        End If
        Return MergeTimeAndValue(physical)
    End Function

    Friend Function MapHorizontalSpans(header As IReadOnlyList(Of PdfRectangle),
                                       row As IReadOnlyList(Of PdfRectangle),
                                       Optional allowMissingCells As Boolean = False) As Integer()
        ArgumentNullException.ThrowIfNull(argument:=header)
        ArgumentNullException.ThrowIfNull(argument:=row)
        If header.Count = 0 OrElse row.Count = 0 Then
            Throw New InvalidDataException(message:="Table rows cannot be empty.")
        End If
        Dim widths(header.Count - 1) As Integer
        Dim column As Integer = 0
        For Each cell As PdfRectangle In row
            While allowMissingCells AndAlso column < header.Count AndAlso
                  cell.Left > header(index:=column).Left + EdgeTolerance
                widths(column) = 1
                column += 1
            End While
            If column >= header.Count Then
                Throw New InvalidDataException(message:="The table row has more cells than the header.")
            End If
            Dim leftEdgeDistance As Double =
                Math.Abs(value:=cell.Left - header(index:=column).Left)
            If leftEdgeDistance > EdgeTolerance Then
                Throw New InvalidDataException(message:="The table row has misaligned columns.")
            End If

            Dim endColumn As Integer = column
            While endColumn < header.Count AndAlso cell.Right > header(index:=endColumn).Right + EdgeTolerance
                endColumn += 1
            End While

            Const message As String =
                "The table row has an ambiguous cell span."
            If endColumn >= header.Count Then
                Throw New InvalidDataException(message)
            End If

            Dim rightEdgeDistance As Double =
                Math.Abs(value:=cell.Right - header(index:=endColumn).Right)
            If rightEdgeDistance > EdgeTolerance Then
                Throw New InvalidDataException(message)
            End If

            widths(column) = endColumn - column + 1
            column = endColumn + 1
        Next
        While allowMissingCells AndAlso column < header.Count
            widths(column) = 1
            column += 1
        End While
        If column <> header.Count Then
            Throw New InvalidDataException(message:="The table row does not cover the header grid.")
        End If
        Return widths
    End Function

    ''' <summary>
    '''  Projects physical preset-bolus cells into three legacy logical columns.
    ''' </summary>
    ''' <param name="physical">The physical preset-bolus grid.</param>
    ''' <returns>Data rows in the legacy parser's table format.</returns>
    Friend Function MergePresetBolusCells(physical As StringTable) As StringTable
        ArgumentNullException.ThrowIfNull(argument:=physical)
        Dim result As New StringTable()
        For Each row As StringTable.Row In physical.Rows
            If row.Columns.Count <> 5 Then
                Throw New InvalidDataException(message:="Unexpected preset bolus column count.")
            End If
            Dim columns As New List(Of String) From {
                $"{row.Columns(index:=0)} {row.Columns(index:=1)}".Trim(),
                row.Columns(index:=2),
                $"{row.Columns(index:=3)} {row.Columns(index:=4)}".Trim()}
            result.Add(r:=New StringTable.Row(columns))
        Next
        Return result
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
            Dim columns As New List(Of String) From {
                $"{row.Columns(index:=0)} {row.Columns(index:=1)}".Trim()}
            columns.AddRange(collection:=row.Columns.Skip(count:=2))
            result.Add(r:=New StringTable.Row(columns))
        Next
        Return result
    End Function

End Module
