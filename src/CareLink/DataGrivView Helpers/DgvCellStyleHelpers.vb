' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Globalization
Imports System.Reflection
Imports System.Runtime.CompilerServices

Friend Module DgvCellStyleHelpers

    Private ReadOnly s_alignmentTable As _
        New Dictionary(Of Type, Dictionary(Of String, DataGridViewCellStyle))

    Friend Const GridCellHorizontalPadding As Integer = 2

    Friend ReadOnly s_columnsToHide As New Dictionary(Of Type, List(Of String)) From {
            {GetType(ActiveInsulin), New List(Of String) From {
            NameOf(ActiveInsulin.Kind),
            NameOf(ActiveInsulin.Version)}},
        {GetType(AutoBasalDelivery), New List(Of String) From {}},
        {GetType(AutoModeStatus), New List(Of String) From {
            NameOf(AutoModeStatus.Kind),
            NameOf(AutoModeStatus.RecordNumber),
            NameOf(AutoModeStatus.Type)}},
        {GetType(BannerState), New List(Of String) From {}},
        {GetType(Basal), New List(Of String) From {}},
        {GetType(BgReading), New List(Of String) From {
            NameOf(BgReading.Kind),
            NameOf(BgReading.Type)}},
        {GetType(Calibration), New List(Of String) From {
            NameOf(Calibration.Kind),
            NameOf(Calibration.Type)}},
        {GetType(CareLinkUserDataRecord), New List(Of String) From {
            NameOf(CareLinkUserDataRecord.ID),
            NameOf(CareLinkUserDataRecord.CareLinkPassword)}},
        {GetType(Insulin), New List(Of String) From {
            NameOf(Insulin.Kind),
            NameOf(Insulin.Timestamp),
            NameOf(Insulin.Type)}},
        {GetType(CurrentUserRecord), New List(Of String) From {}},
        {GetType(LastAlarm), New List(Of String) From {}},
        {GetType(LastSG), New List(Of String) From {
            NameOf(LastSG.Kind),
            NameOf(LastSG.Version)}},
        {GetType(Limit), New List(Of String) From {
            NameOf(Limit.Index),
            NameOf(Limit.Kind),
            NameOf(Limit.Timestamp),
            NameOf(Limit.Version)}},
        {GetType(LowGlucoseSuspended), New List(Of String) From {
            NameOf(LowGlucoseSuspended.Kind),
            NameOf(LowGlucoseSuspended.Type)}},
        {GetType(Meal), New List(Of String) From {
            NameOf(Meal.Kind),
            NameOf(Meal.Type)}},
        {GetType(SG), New List(Of String) From {
            NameOf(SG.Kind),
            NameOf(SG.TimestampAsString),
            NameOf(SG.Version)}},
        {GetType(TherapyAlgorithmState), New List(Of String) From {}},
        {GetType(TimeChange), New List(Of String) From {
            NameOf(TimeChange.Kind),
            NameOf(TimeChange.Type)}}}

    Private Function GetReadableHighlightColor(textColor As Color, backgroundColor As Color) As Color
        Dim isDarkBackground As Boolean = backgroundColor.IsDarkColor()
        Return If(textColor.ToArgb() = Color.Red.ToArgb(),
                  If(isDarkBackground,
                     Color.FromArgb(red:=255, green:=160, blue:=160),
                     Color.FromArgb(red:=192, green:=0, blue:=0)),
                  If(isDarkBackground,
                     Color.Yellow,
                     Color.FromArgb(red:=128, green:=96, blue:=0)))
    End Function

    ''' <summary>
    '''  Applies bold font style to the cell.
    ''' </summary>
    ''' <param name="e">
    '''  The <see cref="DataGridViewCellFormattingEventArgs"/>
    '''  for the cell being formatted.
    ''' </param>
    <Extension>
    Friend Sub CellFormattingApplyBold(e As DataGridViewCellFormattingEventArgs)
        With e.CellStyle
            .Font = New Font(family:= .Font.FontFamily,
                             emSize:= .Font.SizeInPoints + 2.0F,
                             style:=FontStyle.Bold)

        End With
        e.FormattingApplied = True
    End Sub

    ''' <summary>
    '''  Applies the specified highlight color to a cell, or formats its URI selection colors.
    '''  Red and yellow highlights use contrasting backgrounds and remain recognizable when selected.
    ''' </summary>
    ''' <param name="dgv">The <see cref="DataGridView"/> containing the cell.</param>
    ''' <param name="e">
    '''  The <see cref="DataGridViewCellFormattingEventArgs"/> for
    '''  the cell being formatted.
    ''' </param>
    ''' <param name="textColor">The color to use for highlighting.</param>
    ''' <param name="isUri">Indicates if the cell value is a URI.</param>
    <Extension>
    Friend Sub CellFormattingApplyColor(dgv As DataGridView,
                                        e As DataGridViewCellFormattingEventArgs,
                                        textColor As Color,
                                        Optional isUri As Boolean = False)

        Dim value As String = Convert.ToString(e.Value)
        If String.IsNullOrEmpty(value) Then
            e.Value = String.Empty
            e.FormattingApplied = True
            Return
        End If

        If value = ClickToShowDetails Then
            e.Value = value
            Dim row As DataGridViewRow = dgv.Rows(index:=e.RowIndex)
            row.Cells(index:=e.ColumnIndex).ToolTipText = $"{ClickToShowDetails} for {row.Cells(index:=1).Value}."
        End If

        Dim rowRef As DataGridViewRow = dgv.Rows(index:=e.RowIndex)
        With e.CellStyle
            If isUri Then
                Dim uriColor As Color = rowRef.GetTextColor(textColor:=Color.Purple)
                If rowRef.IsDarkRow() Then
                    .SelectionBackColor = uriColor.ContrastingColor()
                    .SelectionForeColor = uriColor
                Else
                    .SelectionBackColor = uriColor
                    .SelectionForeColor = uriColor.ContrastingColor()
                End If
            Else
                If textColor.ToArgb() = Color.Red.ToArgb() OrElse textColor.ToArgb() = Color.Yellow.ToArgb() Then
                    .ForeColor = GetReadableHighlightColor(textColor, backgroundColor:= .BackColor)
                    .SelectionBackColor = Color.FromArgb(red:=0, green:=36, blue:=70)
                    .SelectionForeColor = GetReadableHighlightColor(textColor, backgroundColor:= .SelectionBackColor)
                Else
                    .ForeColor = textColor
                End If
            End If
        End With
        e.FormattingApplied = True
    End Sub

    ''' <summary>
    '''  Formats the cell value as a single-precision floating point
    '''  value with 3 digit roundingType.
    '''  Also sets the foreground color.
    ''' </summary>
    ''' <param name="dgv">The <see cref="DataGridView"/> containing the cell.</param>
    ''' <param name="e">
    '''  The <see cref="DataGridViewCellFormattingEventArgs"/> for
    '''  the cell being formatted.
    ''' </param>
    ''' <param name="TrailingText"></param>
    <Extension>
    Friend Function CellFormattingBasal(
        dgv As DataGridView,
        e As DataGridViewCellFormattingEventArgs,
        Optional TrailingText As String = EmptyString) As Single

        If TrailingText <> EmptyString Then
            TrailingText = $" {TrailingText}"
        End If

        Dim amount As Single = ParseAsSingle(obj:=e.Value)
        Dim provider As CultureInfo = CultureInfo.CurrentUICulture
        e.Value =
            $"{amount.ToString(format:="F3", provider)}{TrailingText}"
        dgv.CellFormattingDefault(e)
        e.CellStyle.Alignment =
            If(e.ColumnIndex > 0,
               DataGridViewContentAlignment.MiddleRight,
               DataGridViewContentAlignment.MiddleCenter)

        e.FormattingApplied = True
        Return amount
    End Function

    ''' <summary>
    '''  Formats the cell value as a date time string.
    '''  If the value is not a valid date, it will leave the value unchanged.
    '''  It also sets the foreground color based on the row's text color.
    ''' </summary>
    ''' <param name="dgv">The <see cref="DataGridView"/> containing the cell.</param>
    ''' <param name="e">
    '''  The <see cref="DataGridViewCellFormattingEventArgs"/> for
    '''  the cell being formatted.
    ''' </param>
    <Extension>
    Friend Sub CellFormattingDateTime(dgv As DataGridView, e As DataGridViewCellFormattingEventArgs)
        Dim value As String = Convert.ToString(e.Value)
        If value <> String.Empty Then
            Try
                e.Value = value.ParseDate(key:=EmptyString)
            Catch ex As Exception
                ' Leave value unchanged if parsing fails
                e.Value = value
            End Try
        End If
        dgv.CellFormattingDefault(e)
    End Sub

    ''' <summary>
    '''  Sets font to default (non-bold) and applies default formatting to the cell.
    ''' </summary>
    ''' <param name="dgv">The <see cref="DataGridView"/> containing the cell.</param>
    ''' <param name="e">
    '''  The <see cref="DataGridViewCellFormattingEventArgs"/> for
    '''  the cell being formatted.
    ''' </param>
    <Extension>
    Friend Sub CellFormattingDefault(dgv As DataGridView, e As DataGridViewCellFormattingEventArgs)
        Dim col As DataGridViewTextBoxColumn =
            TryCast(dgv.Columns(index:=e.ColumnIndex), DataGridViewTextBoxColumn)
        If col IsNot Nothing Then
            e.Value = $"{e.Value}"
            e.CellStyle.Font = New Font(prototype:=e.CellStyle.Font,
                                        newStyle:=FontStyle.Regular)
            e.FormattingApplied = True
        End If
    End Sub

    ''' <summary>
    '''  Formats the cell value as an integer with a message appended,
    '''  and sets the foreground color.
    ''' </summary>
    ''' <param name="dgv">The <see cref="DataGridView"/> containing the cell.</param>
    ''' <param name="e">
    '''  The <see cref="DataGridViewCellFormattingEventArgs"/> for the
    '''  cell being formatted.
    ''' </param>
    ''' <param name="message">The message to append to the value.</param>
    <Extension>
    Friend Sub CellFormattingInteger(dgv As DataGridView,
                                     e As DataGridViewCellFormattingEventArgs,
                                     message As String)
        e.Value = $"{e.Value} {message}"
        dgv.CellFormattingDefault(e)
    End Sub

    <Extension>
    Friend Sub CellFormattingMinutesToTime(dgv As DataGridView,
                                           e As DataGridViewCellFormattingEventArgs,
                                           minutes As Integer)
        ' Format as hh:mm AM/PM or Military time based on the user's preference
        Dim format As String = If(PatientData?.TimeFormat = "HR_12",
                                  "hh:mm tt",
                                  "HH:mm")
        Dim time As Date = Date.MinValue.AddMinutes(value:=minutes)
        e.Value = time.ToString(format)
        dgv.CellFormattingDefault(e)

    End Sub

    ''' <summary>
    '''  Formats the cell value as an SG (Sensor Glucose) value,
    '''  applying color based on TIR (Time In Range) limits.
    ''' </summary>
    ''' <param name="dgv">The <see cref="DataGridView"/> containing the cell.</param>
    ''' <param name="e">
    '''  The <see cref="DataGridViewCellFormattingEventArgs"/> for
    '''  the cell being formatted.
    ''' </param>
    ''' <param name="partialKey">
    '''  The partial column name key to match for formatting.
    ''' </param>
    <Extension>
    Friend Sub CellFormattingSg(dgv As DataGridView, e As DataGridViewCellFormattingEventArgs, partialKey As String)
        Dim sgColumnName As String = dgv.Columns(index:=e.ColumnIndex).Name
        Dim sensorValue As Single = ParseAsSingle(obj:=e.Value).RoundSg
        If Single.IsNaN(f:=sensorValue) OrElse sensorValue.AlmostZero Then
            e.Value = "NaN"
            dgv.CellFormattingApplyColor(e, textColor:=Color.Red)
        Else
            Dim provider As CultureInfo = CultureInfo.CurrentUICulture
            Select Case sgColumnName
                Case partialKey
                    Dim displayValue As Single = If(NativeMmolL,
                                                    (sensorValue / MmolLUnitsDivisor).RoundSg,
                                                    sensorValue)
                    e.Value = displayValue.ToString(format:=GetSgFormat(NativeMmolL),
                                                    provider)
                    If partialKey = "HighLimit" Then
                        If displayValue > GetTirHighLimit(asMmolL:=NativeMmolL) Then
                            dgv.CellFormattingApplyColor(e, textColor:=Color.Yellow)
                            e.CellFormattingApplyBold()
                        Else
                            dgv.CellFormattingDefault(e)
                        End If
                    Else
                        If displayValue < GetTirLowLimit(asMmolL:=NativeMmolL) Then
                            dgv.CellFormattingApplyColor(e, textColor:=Color.Red)
                            e.CellFormattingApplyBold()
                        Else
                            dgv.CellFormattingDefault(e)
                        End If
                    End If
                Case $"{partialKey}MgdL"
                    e.Value = sensorValue.ToString(format:=GetSgFormat(nativeMmolL:=False),
                                                   provider)
                    If partialKey = "HighLimit" Then
                        If sensorValue > GetTirHighLimit(asMmolL:=False) Then
                            dgv.CellFormattingApplyColor(e, textColor:=Color.Yellow)
                        Else
                            dgv.CellFormattingDefault(e)
                        End If
                    Else
                        If sensorValue < GetTirLowLimit(asMmolL:=False) Then
                            dgv.CellFormattingApplyColor(e, textColor:=Color.Red)
                        Else
                            dgv.CellFormattingDefault(e)
                        End If
                    End If
                Case $"{partialKey}MmolL"
                    e.Value = sensorValue.ToString(format:=GetSgFormat(nativeMmolL:=True),
                                                   provider)
                    If partialKey = "HighLimit" Then
                        If sensorValue > GetTirHighLimit(asMmolL:=True) Then
                            dgv.CellFormattingApplyColor(e, textColor:=Color.Yellow)
                        Else
                            dgv.CellFormattingDefault(e)
                        End If
                    Else
                        If sensorValue < GetTirLowLimit(asMmolL:=True) Then
                            dgv.CellFormattingApplyColor(e, textColor:=Color.Red)
                            If NativeMmolL Then
                                e.CellFormattingApplyBold()
                            End If
                        Else
                            dgv.CellFormattingDefault(e)
                        End If
                    End If
            End Select
            e.CellStyle.Alignment = DataGridViewContentAlignment.MiddleRight
        End If
        e.FormattingApplied = True
    End Sub

    ''' <summary>
    '''  Formats the cell value as a single-precision floating point
    '''  value with the specified number of roundingType.
    '''  Also sets the foreground color.
    ''' </summary>
    ''' <param name="dgv">The <see cref="DataGridView"/> containing the cell.</param>
    ''' <param name="e">
    '''  The <see cref="DataGridViewCellFormattingEventArgs"/> for
    '''  the cell being formatted.
    ''' </param>
    ''' <param name="roundingType">The rounding rules to apply.</param>
    ''' <returns>The parsed single value.</returns>
    ''' <param name="TrailingText"></param>
    <Extension>
    Friend Function CellFormattingSingleValue(
        dgv As DataGridView,
        e As DataGridViewCellFormattingEventArgs,
        digits As Integer,
        Optional TrailingText As String = EmptyString) As Single

        Dim amount As Single = ParseAsSingle(obj:=e.Value).RoundToSingle(digits)
        Dim provider As CultureInfo = CultureInfo.CurrentUICulture
        If TrailingText <> EmptyString Then
            TrailingText = $" {TrailingText}"
        End If

        Dim format As String = $"F{digits}"
        e.Value =
            $"{amount.ToString(format, provider)}{TrailingText}"
        dgv.CellFormattingDefault(e)
        e.CellStyle.Alignment =
            If(e.ColumnIndex > 0,
               DataGridViewContentAlignment.MiddleRight,
               DataGridViewContentAlignment.MiddleCenter)

        e.FormattingApplied = True
        Return amount
    End Function

    ''' <summary>
    '''  Formats the cell value to center-align it if it contains
    '''  a single word (no spaces) and column is not 0.
    '''  This is useful for displaying single-word values in a visually appealing manner.
    '''  Only alphabetic words (A-Z, a-z) are considered.
    ''' </summary>
    ''' <param name="dgv">The <see cref="DataGridView"/> containing the cell.</param>
    ''' <param name="e">
    '''  The <see cref="DataGridViewCellFormattingEventArgs"/> for the cell being formatted.
    ''' </param>
    <Extension>
    Friend Sub CellFormattingSingleWord(dgv As DataGridView, e As DataGridViewCellFormattingEventArgs)
        Dim input As String = Convert.ToString(e.Value)
        Dim isMatch As Boolean =
            Text.RegularExpressions.Regex.IsMatch(input, pattern:="^[A-Za-z]+$")
        e.CellStyle.Alignment =
            If(e.ColumnIndex > 0 AndAlso isMatch,
               DataGridViewContentAlignment.MiddleCenter,
               DataGridViewContentAlignment.MiddleLeft)
        e.Value = If(e.Value.ToString = "NA",
                     "N/A",
                     e.Value.ToString.ToTitle)
        dgv.CellFormattingDefault(e)
    End Sub

    ''' <summary>
    '''  Formats the cell value as a title-cased string, replacing line breaks with spaces.
    '''  Also sets the foreground color.
    ''' </summary>
    ''' <param name="dgv">The <see cref="DataGridView"/> containing the cell.</param>
    ''' <param name="e">
    '''  The <see cref="DataGridViewCellFormattingEventArgs"/> for the cell being formatted.
    ''' </param>
    <Extension>
    Friend Sub CellFormattingToTitle(dgv As DataGridView, e As DataGridViewCellFormattingEventArgs)
        e.Value = Convert.ToString(e.Value).Replace(oldValue:=vbCrLf, newValue:=" ").ToTitle
        dgv.CellFormattingDefault(e)
    End Sub

    ''' <summary>
    '''  Formats the cell as a URL, applying a color based on selection state.
    ''' </summary>
    ''' <param name="dgv">The <see cref="DataGridView"/> containing the cell.</param>
    ''' <param name="e">
    '''  The <see cref="DataGridViewCellFormattingEventArgs"/> for the cell being formatted.
    ''' </param>
    <Extension>
    Friend Sub CellFormattingUrl(dgv As DataGridView, e As DataGridViewCellFormattingEventArgs)
        e.Value = Convert.ToString(e.Value)
        Dim cell As DataGridViewCell = dgv.Rows(index:=e.RowIndex).Cells(index:=e.ColumnIndex)
        If cell.Equals(obj:=dgv.CurrentCell) Then
            dgv.CellFormattingApplyColor(e, textColor:=Color.Purple, isUri:=True)
        Else
            Dim textColor As Color = Color.FromArgb(red:=0, green:=160, blue:=204)
            dgv.CellFormattingApplyColor(e, textColor, isUri:=True)
        End If
        e.FormattingApplied = True
    End Sub

    ''' <summary>
    '''  Gets the <see cref="DataGridViewCellStyle"/> for a given column name and data type.
    ''' </summary>
    ''' <typeparam name="T">
    '''  The data record type.
    ''' </typeparam>
    ''' <param name="name">
    '''  The name of the column for which to retrieve the cell style.
    ''' </param>
    ''' <returns>
    '''  The <see cref="DataGridViewCellStyle"/> for the specified column.
    ''' </returns>
    Friend Function GetCellStyle(Of T As Class)(name As String) As DataGridViewCellStyle
        Dim key As Type = GetType(T)
        Dim value As Dictionary(Of String, DataGridViewCellStyle) = Nothing

        If Not s_alignmentTable.TryGetValue(key, value) Then
            value = New Dictionary(Of String, DataGridViewCellStyle)(Comparer)
            s_alignmentTable.Add(key, value)
        End If
        Return ClassPropertiesToColumnAlignment(Of T)(alignmentTable:=value, name)
    End Function

    ''' <summary>
    '''  Gets the formatted <see cref="DataGridViewCellStyle"/> for the
    '''  specified <see cref="DataGridViewCell"/>,
    '''  simulating the formatting event to retrieve the effective style.
    ''' </summary>
    ''' <param name="cell">
    '''  The <see cref="DataGridViewCell"/> to get the formatted style for.
    ''' </param>
    ''' <returns>
    '''  The <see cref="DataGridViewCellStyle"/> as it would appear after formatting.
    ''' </returns>
    <Extension>
    Friend Function GetFormattedStyle(cell As DataGridViewCell) As DataGridViewCellStyle
        Dim dgv As DataGridView = cell.DataGridView
        If dgv Is Nothing Then
            Return cell.InheritedStyle
        End If

        Const bindingAttr As BindingFlags = BindingFlags.IgnoreCase Or
                                            BindingFlags.Instance Or
                                            BindingFlags.NonPublic

        Dim m As MethodInfo = dgv.GetType().GetMethod(
            name:="OnCellFormatting",
            bindingAttr,
            binder:=Nothing,
            types:=New Type() {GetType(DataGridViewCellFormattingEventArgs)},
            modifiers:=Nothing)
        Dim e As New DataGridViewCellFormattingEventArgs(
            cell.ColumnIndex,
            cell.RowIndex,
            cell.Value,
            desiredType:=cell.FormattedValueType,
            cellStyle:=cell.InheritedStyle)
        m.Invoke(obj:=dgv, parameters:=New Object() {e})
        Return e.CellStyle
    End Function

    ''' <summary>
    '''  Sets the align for a specific column in a DataGridView.
    ''' </summary>
    ''' <typeparam name="T">The data record type.</typeparam>
    ''' <param name="columnName">The name of the column to set the align for.</param>
    ''' <param name="alignment">The desired align for the column.</param>
    Friend Function HideColumn(Of T)(item As String) As Boolean
        Dim key As Type = GetType(T)
        Return Not String.IsNullOrWhiteSpace(value:=item) AndAlso
               s_columnsToHide.ContainsKey(key) AndAlso
               s_columnsToHide(key).Contains(item)
    End Function

    ''' <summary>
    '''  Hide column based on column name matching name returned
    '''  by <paramref name="hideColFunc"/>
    ''' </summary>
    ''' <param name="dgv">
    '''  The <see cref="DataGridView"/> whose columns will be hidden.
    ''' </param>
    ''' <typeparam name="T">The type of the data record.</typeparam>
    Friend Sub HideDataGridViewColumnsByName(Of T)(ByRef dgv As DataGridView)
        Dim lastColumnIndex As Integer = dgv.Columns.Count - 1
        For i As Integer = 0 To lastColumnIndex
            If i > 0 AndAlso String.IsNullOrWhiteSpace(value:=dgv.Columns(index:=i).DataPropertyName) Then
                Debugger.Break()
            End If
            Dim item As String = dgv.Columns(index:=i).DataPropertyName
            dgv.Columns(index:=i).Visible = Not HideColumn(Of T)(item)
        Next
    End Sub

    ''' <summary>
    '''  Hides a column if all its cell values match the specified value.
    ''' </summary>
    ''' <param name="dgv">The <see cref="DataGridView"/> containing the column.</param>
    ''' <param name="columnName">The name of the column to check.</param>
    ''' <param name="value">The value to compare against each cell in the column.</param>
    Friend Sub HideUnneededColumns(ByRef dgv As DataGridView, columnName As String, valueList As List(Of String))
        Dim isColumnNeeded As Boolean = False
        Dim column As DataGridViewColumn = dgv.Columns(columnName)

        ' Check each cell in the current column
        For Each row As DataGridViewRow In dgv.Rows
            ' Skip checking new rows (if AllowUserToAddRows is True)
            If Not row.IsNewRow Then
                Dim cellValue As Object = row.Cells(column.Index).Value
                ' If the cell has value different then valueList then the column is needed
                If cellValue IsNot Nothing AndAlso Not valueList.Contains(item:=cellValue.ToString) Then
                    isColumnNeeded = True
                    Exit For
                End If
            End If
        Next
        column.Visible = isColumnNeeded
    End Sub

    ''' <summary>
    '''  Determines if the row uses a dark background color.
    ''' </summary>
    ''' <param name="row">The <see cref="DataGridViewRow"/> to check.</param>
    ''' <returns>
    '''  <see langword="True"/> if the row uses a dark color;
    '''  otherwise, <see langword="False"/>.
    ''' </returns>
    <Extension>
    Friend Function IsDarkRow(row As DataGridViewRow) As Boolean
        Return row.InheritedStyle.BackColor.IsDarkColor()
    End Function

    ''' <summary>
    '''  Sets the alignment and padding, adding horizontal space around the cell content.
    ''' </summary>
    ''' <param name="cellStyle">The <see cref="DataGridViewCellStyle"/> to modify.</param>
    ''' <param name="align">
    '''  The <see cref="DataGridViewContentAlignment"/> to set.
    ''' </param>
    ''' <param name="pad">The <see cref="Padding"/> to set.</param>
    <Extension>
    Friend Sub SetCellStyle(cellStyle As DataGridViewCellStyle,
                            align As DataGridViewContentAlignment,
                            pad As Padding)

        cellStyle.Alignment = align
        cellStyle.Padding = New Padding(left:=pad.Left + GridCellHorizontalPadding, pad.Top,
                                        right:=pad.Right + GridCellHorizontalPadding, pad.Bottom)
    End Sub

End Module
