' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.ComponentModel
Imports System.Configuration
Imports System.Globalization
Imports System.IO
Imports System.Runtime.InteropServices
Imports System.Text
Imports System.Text.Json
Imports System.Threading
Imports System.Windows.Forms.DataVisualization.Charting
Imports DataGridViewColumnControls
Imports Microsoft.Web.WebView2.Core
Imports Microsoft.Win32
Imports TableLayputPanelTop

Public Class Form1

    Private ReadOnly _calibrationToolTip As New ToolTip()
    Private ReadOnly _carbRatio As New ToolTip()

    Private ReadOnly _fallbackLogStatus As New ToolStripStatusLabel() With {
        .AccessibleName = "Fallback log status",
        .BorderSides = ToolStripStatusLabelBorderSides.Left Or ToolStripStatusLabelBorderSides.Right,
        .BorderStyle = Border3DStyle.RaisedOuter,
        .Image = My.Resources.Resources.NotificationAlertRed_16x,
        .IsLink = True,
        .Text = "!",
        .Visible = False}

    Private ReadOnly _pendingHeaderUpdates As New HashSet(Of String)(Comparer)

    Private ReadOnly _processName As String =
        Process.GetCurrentProcess().ProcessName

    Private ReadOnly _refreshDeviceSettingsMenu As New ToolStripMenuItem("Refresh Device Settings Report")
    Private ReadOnly _sensorLifeToolTip As New ToolTip()
    Private ReadOnly _sgMiniDisplay As New SgMiniForm(form1:=Me)
    Private ReadOnly _updatingLock As New Object()
    Private _activeInsulinChartAbsoluteRectangle As RectangleF = RectangleF.Empty
    Private _chartColors As New Dictionary(Of String, KnownColor)(Comparer)
    Private _chartNativeMmolL As Boolean
    Private _dgvSummaryPrevColIndex As Integer = -1
    Private _dgvSummaryPrevRowIndex As Integer = -1
    Private _displayedTimeZoneId As String
    Private _fallbackLogPollTicks As Integer
    Private _fallbackLogTimer As System.Windows.Forms.Timer
    Private _formScale As New SizeF(width:=1.0F, height:=1.0F)
    Private _infusionSetLabel2Backup As String
    Private _infusionSetLabel3Backup As String
    Private _infusionSetLabel4Backup As String
    Private _inMouseMove As Boolean = False
    Private _lastFallbackLogVersion As Long = -1
    Private _lastMarkerTabLocation As (Page As Integer, Tab As Integer) = (Page:=0, Tab:=0)
    Private _lastSummaryTabIndex As Integer = 0
    Private _latestActiveInsulin As Single = 0
    Private _previousLoc As Point
    Private _remainingInsulinList As New List(Of RunningActiveInsulin)
    Private _showBalloonTip As Boolean = True
    Private _summaryChartAbsoluteRectangle As RectangleF
    Private _treatmentMarkerAbsoluteRectangle As RectangleF
    Private _updating As Boolean

    Friend ReadOnly _livePolling As New LivePollingSchedule()
    Friend _livePollingEnabled As Boolean

    Private Shared Property TimeInTightRange As (Uint As UInteger, Str As String)

    ''' <summary>
    '''  Store the Client locally to prevent the LoginDialog from popin up.
    ''' </summary>
    ''' <returns> </returns>
    Friend Shared Property Client As Client2

    Public Shared Property ErrorLookups As New PersistentLookups()

#Region "Overrides"

    ''' <summary>
    '''  Scales the control based on the <paramref name="factor"/>
    '''  and <paramref name="specified"/> bounds.
    '''  This method overrides the base method to adjust the form scale
    '''  and fix SplitContainer controls.
    ''' </summary>
    ''' <param name="factor">The scaling factor.</param>
    ''' <param name="specified">The bounds specified for scaling.</param>
    Protected Overrides Sub ScaleControl(factor As SizeF, specified As BoundsSpecified)
        _formScale = New SizeF(width:=_formScale.Width * factor.Width,
                               height:=_formScale.Height * factor.Height)
        MyBase.ScaleControl(factor, specified)
    End Sub

    ''' <summary>
    '''  Overloaded System Windows Handler.
    ''' </summary>
    ''' <param name="m">Message <see cref="Message"/> structure</param>
    <DebuggerNonUserCode()>
    Protected Overrides Sub WndProc(ByRef m As Message)
        Select Case m.Msg
            Case WM_POWERBROADCAST
                Select Case m.WParam.ToInt32()
                    'headerText passed when system is going on standby / suspended
                    Case PBT_APMQUERYSUSPEND
                        Me.PowerModeChanged(
                            sender:=Nothing,
                            e:=New PowerModeChangedEventArgs(mode:=PowerModes.Suspend))

                        'headerText passed when system is resumed after suspension.
                    Case PBT_APMRESUMESUSPEND
                        Me.PowerModeChanged(
                            sender:=Nothing,
                            e:=New PowerModeChangedEventArgs(mode:=PowerModes.Resume))

                    'headerText passed when system Suspend Failed
                    Case PBT_APMQUERYSUSPENDFAILED
                        Me.PowerModeChanged(
                            sender:=Nothing,
                            e:=New PowerModeChangedEventArgs(mode:=PowerModes.Resume))

                    'headerText passed when system is suspended
                    Case PBT_APMSUSPEND
                        Me.PowerModeChanged(
                            sender:=Nothing,
                            e:=New PowerModeChangedEventArgs(mode:=PowerModes.Suspend))

                    'headerText passed when system is in standby
                    Case PBT_APMSTANDBY
                        Me.PowerModeChanged(
                            sender:=Nothing,
                            e:=New PowerModeChangedEventArgs(mode:=PowerModes.Suspend))

                        'headerText passed when system resumes from standby
                    Case PBT_APMRESUMESTANDBY
                        Me.PowerModeChanged(
                            sender:=Nothing,
                            e:=New PowerModeChangedEventArgs(mode:=PowerModes.Resume))

                        'headerText passed when system resumes from suspend
                    Case PBT_APMRESUMESUSPEND
                        Me.PowerModeChanged(
                            sender:=Nothing,
                            e:=New PowerModeChangedEventArgs(mode:=PowerModes.Resume))

                    'headerText passed when system is resumed automatically
                    Case PBT_APMRESUMEAUTOMATIC
                        Me.PowerModeChanged(
                            sender:=Nothing,
                            e:=New PowerModeChangedEventArgs(mode:=PowerModes.Resume))

                    'headerText passed when system is resumed from critical
                    'suspension possibly due to battery failure
                    Case PBT_APMRESUMECRITICAL

                    'headerText passed when system is low on battery
                    Case PBT_APMBATTERYLOW

                    'headerText passed when system power status changed
                    'from battery to AC power or vice-a-versa
                    Case PBT_APMPOWERSTATUSCHANGE

                    'headerText passed when OEM Event is fired. Not sure what that is??
                    Case PBT_APMOEMEVENT
                End Select
            Case Else
        End Select
        MyBase.WndProc(m)
    End Sub

    ''' <summary>
    ''' Update column headers and selection for a DataGridView. Separated out so
    ''' it can be invoked via BeginInvoke when the control handle isn't created.
    ''' This version also guards against rare layout/binding races by deferring
    ''' when handles are not ready and performing null/disposing checks before
    ''' touching column internals.
    ''' </summary>
    Friend Sub UpdateDgvHeaders(dgv As DataGridView)
        If dgv Is Nothing Then
            Exit Sub
        End If
        Dim pendingKey As String = dgv.Name

        ' If the control or form handle isn't yet created, defer execution to
        ' avoid layout/binding races inside WinForms internals. Track pending
        ' requests so only one update per grid is queued at a time.
        If Not dgv.IsHandleCreated OrElse Me.IsDisposed OrElse Me.Disposing Then
            Dim shouldQueue As Boolean = False
            If String.IsNullOrWhiteSpace(value:=pendingKey) Then
                shouldQueue = True
            Else
                SyncLock _pendingHeaderUpdates
                    If _pendingHeaderUpdates.Add(item:=pendingKey) Then
                        shouldQueue = True
                    End If
                End SyncLock
            End If

            If shouldQueue AndAlso Me.IsHandleCreated Then
                Try
                    Dim method As Action =
                        Sub()
                            Me.UpdateDgvHeaders(dgv)
                        End Sub
                    Me.BeginInvoke(method)
                Catch
                    If Not String.IsNullOrWhiteSpace(value:=pendingKey) Then
                        SyncLock _pendingHeaderUpdates
                            _pendingHeaderUpdates.Remove(item:=pendingKey)
                        End SyncLock
                    End If
                    ' If BeginInvoke fails, bail out silently; we can't do more here.
                End Try
            End If
            Return
        End If

        If Not String.IsNullOrWhiteSpace(value:=pendingKey) Then
            SyncLock _pendingHeaderUpdates
                _pendingHeaderUpdates.Remove(item:=pendingKey)
            End SyncLock
        End If

        If dgv.ColumnCount > 0 Then
            Dim lastColumnIndex As Integer = dgv.ColumnCount - 1
            For Each column As DataGridViewColumn In dgv.Columns
                With dgv.Columns(column.Index)
                    If .Index = lastColumnIndex Then
                        dgv.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.False
                        .DefaultCellStyle.WrapMode = DataGridViewTriState.True
                        If .AutoSizeMode = Fill Then
                            .DefaultCellStyle.WrapMode = DataGridViewTriState.True
                        End If
                    Else
                        If s_wrappedDataGridView.Contains(item:=dgv.Name) Then
                            If .Index = 0 Then
                                Debugger.Break()
                            End If
                            Dim result As String = String.Empty
                            If s_wrappedStrings.TryGetPrefixMatch(.HeaderText, result) Then
                                ' Perform an idempotent, start-of-string replacement instead of
                                ' using String.Replace which may modify multiple occurrences
                                ' and produce repeated insertions on subsequent refreshes.
                                Dim trimChars As Char() = {" "c, NonBreakingSpace}
                                Dim prefix As String = result.TrimEnd(trimChars)

                                ' Only adjust the header if it literally starts with the matched
                                ' result (preserves existing wrapped headers and avoids repeated
                                ' replacements). Trim any leading spaces from the remainder.
                                If .HeaderText.StartsWith(value:=result, ComparisonType) Then
                                    Dim rest As String = .HeaderText.Substring(startIndex:=result.Length)
                                    rest = rest.TrimStart(trimChars)
                                    .HeaderText = $"{prefix}{vbCrLf}{rest}"
                                End If

                                .HeaderCell.Style.WrapMode = DataGridViewTriState.True
                                .DefaultCellStyle.WrapMode = DataGridViewTriState.True
                            Else
                                column.HeaderCell.Style.WrapMode = DataGridViewTriState.False
                            End If
                        End If
                    End If
                End With
            Next
        End If

        dgv.ConfigureContentColumnSizing()
        If dgv.Name = NameOf(DgvSummary) Then
            If _dgvSummaryPrevRowIndex.IsBetweenExclusive(lowerBound:=0, upperBound:=dgv.RowCount) AndAlso
               _dgvSummaryPrevColIndex.IsBetweenExclusive(lowerBound:=0, upperBound:=dgv.ColumnCount) Then
                ' Restore the previous selection in the Summary DataGridView
                ' if its not empty or Row(0).Cell(0).
                dgv.CurrentCell = dgv.Rows(index:=_dgvSummaryPrevRowIndex).Cells(index:=_dgvSummaryPrevColIndex)
                dgv.Rows(index:=_dgvSummaryPrevRowIndex).Selected = True
                dgv.FirstDisplayedScrollingRowIndex = _dgvSummaryPrevRowIndex
            End If
        Else
            ' Clear the selection of all DataGridViews except Summary DataGridView.
            dgv.ClearSelection()
        End If
    End Sub

#End Region 'Overrides

#Region "Chart Objects"

#Region "Chart"

    Private WithEvents ActiveInsulinChart As Chart
    Private WithEvents SummaryChart As Chart
    Private WithEvents TimeInRangeChart As Chart
    Private WithEvents TreatmentMarkersChart As Chart

#End Region

#Region "Legends"

    Friend _activeInsulinChartLegend As Legend
    Friend _summaryChartLegend As Legend
    Friend _treatmentMarkersChartLegend As Legend

    Private Sub ShowHideLegends()
        Dim showLegend As Boolean = s_totalAutoCorrection > 0
        ShowHideLegendItem(
            showLegend,
            legendString:="Auto Correction",
            activeInsulinChartLegend:=_activeInsulinChartLegend,
            homeChartLegend:=_summaryChartLegend,
            treatmentMarkersChartLegend:=_treatmentMarkersChartLegend)

        Dim predicate As Func(Of LowGlucoseSuspended, Boolean) =
            Function(s As LowGlucoseSuspended) As Boolean
                Return s.DeliverySuspended
            End Function

        showLegend = SuspendedMarkers.Any(predicate)

        ShowHideLegendItem(showLegend,
                           legendString:="Suspend",
                           activeInsulinChartLegend:=_activeInsulinChartLegend,
                           homeChartLegend:=_summaryChartLegend,
                           treatmentMarkersChartLegend:=_treatmentMarkersChartLegend)

        ' Temp Target legend item only exists on the summary chart legend.
        Dim tempTargetIndex As Integer = _summaryChartLegend.CustomItems.IndexOfLabel(legendString:="Temp Target")
        If tempTargetIndex >= 0 Then
            Dim tempTargetItem As LegendItem = _summaryChartLegend.CustomItems(index:=tempTargetIndex)
            Dim showTempTarget As Boolean =
                Me.SummaryTempTargetSeries IsNot Nothing AndAlso Me.SummaryTempTargetSeries.Points.Count > 0
            If tempTargetItem.Enabled <> showTempTarget Then
                tempTargetItem.Enabled = showTempTarget
            End If
        End If
    End Sub

#End Region

#Region "Common Series"

    Private Property ActiveInsulinActiveInsulinSeries As Series
    Private Property ActiveInsulinAutoCorrectionSeries As Series
    Private Property ActiveInsulinBasalSeries As Series
    Private Property ActiveInsulinMarkerSeries As Series
    Private Property ActiveInsulinMinBasalSeries As Series
    Private Property ActiveInsulinSgSeries As Series
    Private Property ActiveInsulinSuspendSeries As Series
    Private Property ActiveInsulinTargetSeries As Series
    Private Property ActiveInsulinTimeChangeSeries As Series
    Private Property SummaryAutoCorrectionSeries As Series
    Private Property SummaryBasalSeries As Series
    Private Property SummaryHighLimitSeries As Series
    Private Property SummaryHighTiTRSeries As Series
    Private Property SummaryLowLimitSeries As Series
    Private Property SummaryMarkerSeries As Series
    Private Property SummaryMinBasalSeries As Series
    Private Property SummarySgSeries As Series
    Private Property SummarySuspendSeries As Series
    Private Property SummaryTargetSgSeries As Series
    Private Property SummaryTempTargetSeries As Series
    Private Property SummaryTimeChangeSeries As Series
    Private Property TimeInRangeSeries As New Series
    Private Property TreatmentAutoCorrectionSeries As Series
    Private Property TreatmentBasalSeries As Series
    Private Property TreatmentMarkersSeries As Series
    Private Property TreatmentMinBasalSeries As Series
    Private Property TreatmentSgSeries As Series
    Private Property TreatmentSuspendSeries As Series
    Private Property TreatmentTargetSeries As Series
    Private Property TreatmentTimeChangeSeries As Series

#End Region 'Common Series

#Region "Titles"

    Private WithEvents ActiveInsulinChartTitle As Title
    Private WithEvents TreatmentMarkersChartTitle As Title

#End Region ' Titles

#End Region ' Chart Objects

#Region "Events"

#Region "Chart Events"

    ''' <summary>
    '''  Handles the <see cref="Chart.CursorPositionChanging"/> event for
    '''  the <see cref="ActiveInsulinChart"/> and <see cref="SummaryChart"/>.
    '''  Starts the cursor timer when the cursor position is changing,
    '''  if the program is initialized.
    ''' </summary>
    ''' <param name="sender">The source of the event, a <see cref="Chart"/> control.</param>
    ''' <param name="e">A <see cref="CursorEventArgs"/> that contains the event data.</param>
    Private Sub Chart_CursorPositionChanging(sender As Object, e As CursorEventArgs) _
        Handles ActiveInsulinChart.CursorPositionChanging, SummaryChart.CursorPositionChanging

        If Not ProgramInitialized Then
            Exit Sub
        End If

        Me.CursorTimer.Interval = ThirtySecondsInMilliseconds
        Me.CursorTimer.Start()
    End Sub

    ''' <summary>
    '''  Handles the <see cref="Chart.MouseLeave"/> event for the
    '''  <see cref="ActiveInsulinChart"/>, <see cref="SummaryChart"/>,
    '''  and <see cref="TreatmentMarkersChart"/>. Hides the callout annotation
    '''  when the mouse leaves the chart area.
    ''' </summary>
    ''' <param name="sender">The source of the event, a <see cref="Chart"/> control.</param>
    ''' <param name="e">An <see cref="EventArgs"/> that contains the event data.</param>
    Private Sub Chart_MouseLeave(sender As Object, e As EventArgs) Handles _
        SummaryChart.MouseLeave ',
        Me.InfusionSetDataRestore()
    End Sub

    ''' <summary>
    '''  Handles the <see cref="Chart.MouseMove"/> event for
    '''  the <see cref="ActiveInsulinChart"/>, <see cref="SummaryChart"/>,
    '''  and <see cref="TreatmentMarkersChart"/>. Displays context-sensitive
    '''  information in a panel or callout when the mouse moves over a data point.
    '''  Shows details such as marker type, headerText, and time,
    '''  or sensor glucose information, depending on the series.
    ''' </summary>
    ''' <param name="sender">The source of the event, a <see cref="Chart"/> control.</param>
    ''' <param name="e">A <see cref="MouseEventArgs"/> that contains the event data.</param>
    Private Sub Chart_MouseMove(sender As Object, e As MouseEventArgs) _
        Handles ActiveInsulinChart.MouseMove,
                SummaryChart.MouseMove,
                TreatmentMarkersChart.MouseMove

        If Not ProgramInitialized Then
            Exit Sub
        End If

        Dim chart1 As Chart = CType(sender, Chart)

        If e.Button <> MouseButtons.None OrElse
           e.Clicks > 0 OrElse
           e.Location = _previousLoc Then
            Exit Sub
        End If
        _inMouseMove = True
        _previousLoc = e.Location
        Dim yInPixels As Double
        Dim isHomePage As Boolean = chart1.Name = NameOf(SummaryChart)
        Try
            yInPixels = chart1.ChartAreas(name:=NameOf(ChartArea)).AxisY2.ValueToPixelPosition(axisValue:=e.Y)
        Catch ex As Exception
            yInPixels = Double.NaN
        End Try
        If Double.IsNaN(d:=yInPixels) Then
            _inMouseMove = False
            Me.ShowCursorControls(showWhat:=CursorInfo.Hide1, showInfusionSet:=True)
            Exit Sub
        End If
        Dim result As HitTestResult
        Try
            result = chart1.HitTest(e.X, e.Y, ignoreTransparent:=True)
            If result.Series Is Nothing OrElse
               chart1.Name = "" OrElse
               result.PointIndex = -1 Then
                If isHomePage Then
                    Me.InfusionSetDataRestore()
                End If
                Exit Sub
            End If

            Dim currentDataPoint As DataPoint =
                result.Series.Points(index:=result.PointIndex)

            If currentDataPoint.IsEmpty OrElse currentDataPoint.Color = Color.Transparent Then
                Me.InfusionSetDataRestore()
                Exit Sub
            End If

            Dim showWhat As CursorInfo
            Select Case result.Series.Name
                Case HighLimitSeriesName,
                     HighTiTRSeriesName,
                     LowLimitSeriesName,
                     TargetSgSeriesName,
                     TempTargetSeriesName

                    Me.InfusionSetDataRestore()
                Case MarkerSeriesName, BasalSeriesName
                    Dim markerTags As List(Of String) =
                        currentDataPoint.Tag.
                                         ToString.
                                         Split(separator:=":"c).
                                         ToList()
                    If markerTags.Count <= 1 Then
                        If chart1.Name = NameOf(TreatmentMarkersChart) Then
                            Dim callout As CalloutAnnotation =
                                chart1.FindAnnotation(lastDataPoint:=currentDataPoint)
                            callout.BringToFront()
                        Else
                            Me.ShowCursorControls(showWhat:=CursorInfo.Show1, showInfusionSet:=False)
                        End If
                        Exit Sub
                    End If

                    Dim markerTag0 As String = markerTags(index:=0).Trim
                    If isHomePage Then
                        Dim xValue As Date = Date.FromOADate(d:=currentDataPoint.XValue)
                        SetFontIfChanged(lbl:=Me.CursorMessage2Label, newFont:=s_font12Bold)
                        Select Case markerTags.Count
                            Case 2
                                Dim markerTag1 As String = markerTags(index:=1).Trim
                                If markerTag0 = "Note" Then
                                    Exit Select
                                End If
                                Dim amount As Double
                                Dim split As String() = markerTag1.Split(separator:=" "c)
                                If split.Length = 2 Then
                                    amount = CDbl(split(0))
                                Else
                                    Dim trimChars As Char() = {" "c, "U"c}
                                    amount = CDbl(markerTag1.TrimEnd(trimChars))
                                End If
                                If split.Length = 1 AndAlso amount.AlmostZero Then
                                    showWhat = CursorInfo.Show3
                                    Me.CursorMessage1Label.Text = "Calibration"
                                    Me.CursorMessage2Label.Text = "Only"
                                    Me.CursorPictureBoxUpdate(imageId:=ImageEnum.CalibrationDotRed)
                                Else
                                    Select Case markerTag0
                                        Case "Auto Basal",
                                             "Auto Correction",
                                             "Basal",
                                             "Bolus",
                                             "Manual Basal",
                                             "Min Auto Basal"
                                            showWhat = CursorInfo.Hide1
                                            Me.CursorMessage2Label.Text = markerTag0
                                            Me.CursorMessage3Label.Text = markerTag1
                                            Me.CursorMarkerPictureBox.Visible = False
                                            Me.CursorPictureBoxUpdate(imageId:=ImageEnum.InsulinVial)
                                        Case "Meal"
                                            showWhat = CursorInfo.Hide1
                                            Me.CursorMessage2Label.Text = markerTag0
                                            Me.CursorMessage3Label.Text = markerTag1
                                            Me.CursorPictureBoxUpdate(imageId:=ImageEnum.MealImageLarge)
                                        Case Else
                                            Debugger.Break()
                                            Me.InfusionSetDataRestore()
                                            Return
                                    End Select
                                End If

                                Dim eventTime As String =
                                    Date.FromOADate(currentDataPoint.XValue).ToString(format:=TimeWithMinuteFormat)
                                If showWhat = CursorInfo.Hide1 Then
                                    Me.CursorMessage4Label.Text = eventTime
                                Else
                                    Me.CursorMessage3Label.Text = eventTime
                                End If
                                Me.ShowCursorControls(showWhat, showInfusionSet:=False)
                            Case 3
                                Me.CursorMessage1Label.Text =
                                    $"{markerTag0}@{xValue.ToString(format:=TimeWithMinuteFormat)}"
                                Me.CursorMessage2Label.Text = markerTags(index:=1).Trim
                                Me.CursorMessage3Label.Text = markerTags(index:=2).Trim
                                Dim sgVal As Single =
                                    markerTags(index:=2).Trim.
                                                         Split(separator:=" ")(0).
                                                         ParseSingle().RoundSg()
                                Me.CursorMessage4Label.Text =
                                    If(NativeMmolL,
                                       $"{CInt(sgVal * MmolLUnitsDivisor)} mg/dL",
                                       $"{sgVal / MmolLUnitsDivisor:F1} mmol/L")
                                Select Case markerTags(index:=1).Trim
                                    Case "Calibration accepted",
                                         "Calibration not accepted"
                                        Me.CursorPictureBoxUpdate(imageId:=ImageEnum.CalibrationDotRed)
                                    Case "Not used for calibration"
                                        Me.CursorPictureBoxUpdate(imageId:=ImageEnum.CalibrationDot)
                                        Me.CursorMessage2Label.SetFontIfChanged(newFont:=s_font11Bold)
                                End Select
                                Me.ShowCursorControls(showWhat:=CursorInfo.ShowAll, showInfusionSet:=False)
                            Case Else
                                Me.InfusionSetDataRestore()
                        End Select
                    End If
                    chart1.SetUpCallout(currentDataPoint, markerTags)

                Case SgSeriesName
                    Me.CursorMessage1Label.Text = "Sensor Glucose"
                    Dim yValue As Double = currentDataPoint.YValues(0)
                    Me.CursorMessage2Label.Text =
                        $"{yValue.RoundToStep()} {BgUnits}"
                    Me.CursorMessage3Label.Text =
                        If(NativeMmolL,
                           $"{CInt(yValue * MmolLUnitsDivisor)} mg/dL",
                           $"{yValue / MmolLUnitsDivisor:F1} mmol/L")

                    Dim format As String = TimeWithMinuteFormat
                    Me.CursorMessage4Label.Text =
                        Date.FromOADate(currentDataPoint.XValue).ToString(format)
                    Me.ShowCursorControls(showWhat:=CursorInfo.ShowAll,
                                          showInfusionSet:=False)
                    Me.CursorPictureBoxUpdate(imageId:=ImageEnum.CalibrationDotSmall)
                Case ActiveInsulinSeriesName
                    chart1.SetupCallout(currentDataPoint,
                                        text:=$"Sensor Glucose {Me.CursorMessage2Label.Text}")
                Case SuspendSeriesName, TimeChangeSeriesName
                    Me.ShowCursorControls(showWhat:=CursorInfo.Show3,
                                          showInfusionSet:=False)
                Case ActiveInsulinSeriesName
                    Dim yValue As Single =
                        currentDataPoint.YValues.FirstOrDefault().RoundToStep()
                    chart1.SetupCallout(currentDataPoint,
                                        text:=$"Theoretical Active Insulin {yValue:F3} U")
                    Me.ShowCursorControls(showWhat:=CursorInfo.Show3,
                                          showInfusionSet:=False)
                Case Else
                    Debugger.Break()
            End Select
        Catch ex As Exception
            Debugger.Break()
            result = Nothing
        Finally
            _inMouseMove = False
        End Try
    End Sub

    Private Sub CursorPictureBoxUpdate(imageId As ImageEnum)
        Try
            ' We have a dedicated marker PictureBox use it.
            ' Hide the infusion image while showing transient marker to avoid
            ' both PictureBoxes appearing simultaneously.
            Me.InfustionSetPictureBox.Visible = False
            Application.DoEvents()
            Me.CursorMarkerPictureBox.UpdatePictureBox(imageId)
            Me.CursorMarkerPictureBox.Visible = True
            Me.CursorMarkerPictureBox.CenterXOnControl(parent:=Me.CursorMessage2Label)
        Catch ex As Exception
            Debugger.Break()
        End Try
    End Sub

    Private Sub InfusionSetDataRestore()
        Me.CursorMessage2Label.Text = _infusionSetLabel2Backup
        Me.CursorMessage3Label.Text = _infusionSetLabel3Backup
        Me.CursorMessage4Label.Text = _infusionSetLabel4Backup
        Me.ShowCursorControls(showWhat:=CursorInfo.Hide1, showInfusionSet:=True)
        Me.InfustionSetPictureBox.Show()
    End Sub

    Private Sub InfusionSetInitialize()
        _infusionSetLabel2Backup = "Infusion Set"
        _infusionSetLabel3Backup = "Life"
        _infusionSetLabel4Backup = "Unknown!"
        Try
            Me.CursorMessage1Label.Visible = False
            Me.InfustionSetPictureBox.SizeMode = PictureBoxSizeMode.Normal
            ' Create a dedicated PictureBox for transient cursor/marker icons so
            ' updates to markers do not change the infusion PictureBox SizeMode/Size.
            Me.InfusionSetDataRestore()
        Catch ex As Exception
            Debugger.Break()
        End Try
    End Sub

    Private Sub InfusionSetUpdate()
        If PatientData Is Nothing Then
            _infusionSetLabel2Backup = "Infusion Set"
            _infusionSetLabel3Backup = "Life"
            _infusionSetLabel4Backup = "Unknown!"
        Else
            Dim infusionRemainingDuration As Integer =
                PatientData.InfusionRemainingDuration
            ' Assign tooltip text to PictureBox
            If infusionRemainingDuration = 0 Then
                _infusionSetLabel2Backup = "Infusion Set"
                _infusionSetLabel3Backup = "Expired"
                _infusionSetLabel4Backup = "Change Now"
            Else
                Const showMinutes As Boolean = False
                Dim caption As String =
                $"{infusionRemainingDuration.MinutesToDaysHoursMinutes(showMinutes)}"
                _infusionSetLabel2Backup = "Infusion Set Life"
                _infusionSetLabel3Backup = caption
                _infusionSetLabel4Backup = "Left"
            End If
        End If
        Me.CursorMessage2Label.Text = _infusionSetLabel2Backup
        Me.CursorMessage3Label.Text = _infusionSetLabel3Backup
        Me.CursorMessage4Label.Text = _infusionSetLabel4Backup
        Me.ShowCursorControls(showWhat:=CursorInfo.Hide1, showInfusionSet:=True)
        Me.ScheduleInfusionSetRefresh(pictureBox:=Me.InfustionSetPictureBox)
    End Sub

    Private Sub ShowCursorControls(showWhat As CursorInfo,
                                   showInfusionSet As Boolean)
        Me.CursorMessage1Label.SetControlVisibility(visible:=(showWhat And CursorInfo.Show1) <> 0)
        Me.CursorMessage2Label.SetControlVisibility(visible:=(showWhat And CursorInfo.Mask2) <> 0)
        Me.CursorMessage3Label.SetControlVisibility(visible:=(showWhat And CursorInfo.Mask3) <> 0)
        Me.CursorMessage4Label.SetControlVisibility(visible:=(showWhat And CursorInfo.Mask4) <> 0)
        ' If a transient marker is currently visible, keep the infusion image hidden
        ' to prevent both PictureBoxes appearing at the same time.
        Me.CursorMarkerPictureBox.Visible = Not showInfusionSet
        Me.InfustionSetPictureBox.Visible = showInfusionSet
        Application.DoEvents()
    End Sub

#Region "Paint Events"

    ''' <summary>
    '''  Handles the <see cref="Chart.PostPaint"/> event
    '''  for the <see cref="ActiveInsulinChart"/>.
    '''  Draws additional graphics or overlays after the chart is painted,
    '''  such as insulin and meal markers.
    '''  Skips painting if a mouse move is in progress, the chart is updating,
    '''  or the program is not initialized.
    ''' </summary>
    ''' <param name="sender">The source chart control.</param>
    ''' <param name="e">A <see cref="ChartPaintEventArgs"/> containing event data.</param>
    <DebuggerNonUserCode()>
    Private Sub ActiveInsulinChart_PostPaint(sender As Object, e As ChartPaintEventArgs) _
        Handles ActiveInsulinChart.PostPaint

        If _inMouseMove Then
            Exit Sub
        End If
        SyncLock _updatingLock
            If _updating Then
                Exit Sub
            End If
            If Not ProgramInitialized Then
                _activeInsulinChartAbsoluteRectangle = RectangleF.Empty
                Exit Sub
            End If
            e.PostPaintSupport(chartRelativePosition:=_activeInsulinChartAbsoluteRectangle,
                               insulinDictionary:=s_activeInsulinMarkers,
                               mealDictionary:=Nothing,
                               otherDictionary:=Nothing,
                               timeChangedDictionary:=s_activeTimeChangedMarkers,
                               offset:=ImageOffsetEnum.Center,
                               paintOnY2:=True)
        End SyncLock
    End Sub

    ''' <summary>
    '''  Schedules generation of an image on a background thread and assigns it to the provided PictureBox.
    '''  The generator function receives the target size and must return a Bitmap (or Nothing on failure).
    '''  The UI assignment and previous-image disposal are handled automatically on the UI thread.
    ''' </summary>
    ''' <param name="pictureBox">
    '''  The PictureBox to update with the generated image.
    ''' </param>
    ''' <param name="generator">
    '''  A function that generates a Bitmap given a Size.
    ''' </param>
    Private Sub ScheduleImageRefresh(pictureBox As PictureBox, generator As Func(Of Size, Bitmap))
        If pictureBox Is Nothing OrElse
           pictureBox.Width = 0 OrElse
           pictureBox.Height = 0 Then
            Exit Sub
        End If

        Dim action As Action =
            Sub()
                Dim newBmp As Bitmap = Nothing
                Try
                    newBmp = generator.Invoke(arg:=pictureBox.Size)
                    If newBmp Is Nothing Then
                        Exit Sub
                    End If

                    ' Assign on UI thread
                    If Me.IsHandleCreated Then
                        Dim method As New MethodInvoker(
                            Sub()
                                Dim prev As Image = Nothing
                                If pictureBox IsNot Nothing Then
                                    prev = pictureBox.Image
                                    pictureBox.Image = newBmp
                                    pictureBox.Invalidate()
                                End If
                                If prev IsNot Nothing AndAlso Not ReferenceEquals(prev, newBmp) Then
                                    Try
                                        prev.Dispose()
                                    Catch
                                        Debugger.Break()
                                    End Try
                                End If
                            End Sub)
                        Me.BeginInvoke(method)
                    Else
                        ' UI not available: dispose generated image
                        Try
                            newBmp.Dispose()
                        Catch
                            Debugger.Break()
                        End Try
                    End If
                Catch ex As Exception
                    If newBmp IsNot Nothing Then
                        Try
                            newBmp.Dispose()
                        Catch
                            Debugger.Break()
                        End Try
                    End If
                End Try
            End Sub

        Task.Run(action)
    End Sub

    ''' <summary>
    '''  Backwards-compatible wrapper that uses the general ScheduleImageRefresh
    '''  and passes the pump-battery-specific generator. The generator closure
    '''  captures PatientData at execution time so no hard-coded image
    '''  or PatientData references remain in the scheduling infrastructure.
    ''' </summary>
    ''' <param name="puctureBox">
    '''  The PictureBox to update with the generated image.
    ''' </param>
    Private Sub ScheduleInfusionSetRefresh(pictureBox As PictureBox)
        Dim generator As Func(Of Size, Bitmap) =
            Function(canvasSize As Size)
                Dim infusionRemainingDuration As Integer = 0
                Dim image As Bitmap = Nothing
                If PatientData IsNot Nothing AndAlso PatientData.InfusionRemainingDuration >= 0 Then
                    infusionRemainingDuration = PatientData.InfusionRemainingDuration
                    image = GetOrCreateInfusionComposite(imageId:=ImageEnum.InfusionLifeMaster,
                                                         emptyImageId:=ImageEnum.InfusionLifeExpired,
                                                         canvasSize,
                                                         infusionRemainingDuration)
                Else
                    image = GetBitmapFromCache(imageId:=ImageEnum.InfusionLifeUnknown,
                                               canvasSize)
                End If
                Return image
            End Function

        Me.ScheduleImageRefresh(pictureBox, generator)
    End Sub

    ''' <summary>
    '''  Backwards-compatible wrapper that uses the general ScheduleImageRefresh
    '''  and passes the pump-battery-specific generator. The generator closure
    '''  captures PatientData at execution time so no hard-coded image or patient
    '''  references remain in the scheduling infrastructure.
    ''' </summary>
    ''' <param name="puctureBox">
    '''  The PictureBox to update with the generated image.
    ''' </param>
    Private Sub SchedulePumpBatteryRefresh(pictureBox As PictureBox)
        Dim generator As Func(Of Size, Bitmap) =
            Function(canvasSize As Size)
                Dim pumpMinutes As Integer = 0
                If PatientData IsNot Nothing Then
                    pumpMinutes = PatientData.PumpBatteryLevelTime
                End If
                Return GetOrCreatePumpBatteryComposite(imageId:=ImageEnum.PumpBatteryFlexMaster,
                                                       canvasSize,
                                                       pumpBatteryLevelMinutes:=pumpMinutes)
            End Function

        Me.ScheduleImageRefresh(pictureBox, generator)
    End Sub

    ''' <summary>
    '''  Handles the <see cref="Chart.PostPaint"/> event for the <see cref="SummaryChart"/>.
    '''  Draws overlays such as insulin and meal markers after the summary chart is painted.
    '''  Skips painting if a mouse move is in progress,
    '''  the chart is updating, or the program is not initialized.
    ''' </summary>
    ''' <param name="sender">The source chart control.</param>
    ''' <param name="e">A <see cref="ChartPaintEventArgs"/> containing event data.</param>
    <DebuggerNonUserCode()>
    Private Sub SummaryChart_PostPaint(sender As Object, e As ChartPaintEventArgs) Handles SummaryChart.PostPaint
        If _inMouseMove Then
            Exit Sub
        End If
        SyncLock _updatingLock
            If _updating Then
                Exit Sub
            End If
            If Not ProgramInitialized Then
                _activeInsulinChartAbsoluteRectangle = RectangleF.Empty
                Exit Sub
            End If
            e.PostPaintSupport(chartRelativePosition:=_summaryChartAbsoluteRectangle,
                               insulinDictionary:=s_summaryMarkersInsulin,
                               mealDictionary:=s_summaryMarkersMeal,
                               otherDictionary:=s_summaryMarkersOther,
                               timeChangedDictionary:=s_summaryMarkersTimeChanged,
                               offset:=ImageOffsetEnum.Center,
                               paintOnY2:=True)
            e.PaintDayNightLimitMarkers()
        End SyncLock
    End Sub

    ''' <summary>
    '''  Handles the <see cref="Chart.PostPaint"/> event
    '''  for the <see cref="TreatmentMarkersChart"/>.
    '''  Draws overlays such as insulin and meal markers after the
    '''  treatment markers chart is painted.
    '''  Skips painting if a mouse move is in progress, the chart is updating,
    '''  or the program is not initialized.
    ''' </summary>
    ''' <param name="sender">The source chart control.</param>
    ''' <param name="e">A <see cref="ChartPaintEventArgs"/> containing event data.</param>
    <DebuggerNonUserCode()>
    Private Sub TreatmentMarkersChart_PostPaint(sender As Object, e As ChartPaintEventArgs) _
        Handles TreatmentMarkersChart.PostPaint

        If _inMouseMove Then
            Exit Sub
        End If
        SyncLock _updatingLock
            If _updating Then
                Exit Sub
            End If
            If Not ProgramInitialized Then
                _activeInsulinChartAbsoluteRectangle = RectangleF.Empty
                Exit Sub
            End If
            e.PostPaintSupport(chartRelativePosition:=_treatmentMarkerAbsoluteRectangle,
                               insulinDictionary:=s_treatmentMarkersInsulin,
                               mealDictionary:=s_treatmentMarkersMeal,
                               otherDictionary:=Nothing,
                               timeChangedDictionary:=s_treatmentMarkersTimeChanged,
                               offset:=ImageOffsetEnum.Center,
                               paintOnY2:=False)
        End SyncLock
    End Sub

#End Region ' Post Paint Events

#End Region ' Chart Events

#Region "DGV Events"

#Region "DGV Global Event Helper"

    ''' <summary>
    '''  Handles the <see cref="DataGridView.CellFormatting"/> event
    '''  for multiple <see cref="DataGridView"/>.
    '''  Formats the cell values based on their type and applies specific styles.
    ''' </summary>
    ''' <param name="sender">The DataGridView control.</param>
    ''' <param name="e">
    '''  A <see cref="DataGridViewCellFormattingEventArgs"/> containing event data.
    ''' </param>
    ''' <remarks>
    '''  Validate minimal prerequisites for inlined formatters.
    ''' </remarks>
    Private Shared Function DgvCellFormattingValidate(dgv As DataGridView,
                                                      e As DataGridViewCellFormattingEventArgs,
                                                      ByRef columnName As String) As Boolean
        If e.Value Is Nothing OrElse e.Value Is DBNull.Value Then
            e.Value = String.Empty
        End If
        If e.ColumnIndex < 0 OrElse e.ColumnIndex >= dgv.Columns.Count Then
            Return False
        End If
        If Not dgv.Columns(index:=e.ColumnIndex).Visible Then
            Return False
        End If

        columnName = dgv.Columns(index:=e.ColumnIndex).Name
        Return True
    End Function

    ''' <summary>
    '''  Handles the <see cref="DataGridView.DataBindingComplete"/> event.
    '''  This event is raised when the data binding operation is complete.
    '''  It clears the selection of all DataGridViews to ensure no cells
    '''  are selected after data binding.
    ''' </summary>
    ''' <param name="sender">The source of the event.</param>
    ''' <param name="e">
    '''  The <see cref="DataGridViewBindingCompleteEventArgs"/> containing the event data.
    ''' </param>
    ''' <remarks>
    '''  This event is used to customize the appearance of DataGridViews
    '''  after data binding is complete.
    ''' </remarks>
    Private Sub Dgv_DataBindingComplete(sender As Object, e As DataGridViewBindingCompleteEventArgs) Handles _
        DgvBasalPerHour.DataBindingComplete,
        DgvCareLinkUsers.DataBindingComplete,
        DgvCurrentUser.DataBindingComplete,
        DgvSummary.DataBindingComplete

        Dim dgv As DataGridView = CType(sender, DataGridView)

        If dgv Is Nothing Then
            Exit Sub
        End If

        dgv.ConfigureContentColumnSizing()
        Try
            ' Defer header/column updates to the UI message loop when the control
            ' handle is not yet created to avoid NullReferenceExceptions inside
            ' WinForms internals. Use BeginInvoke to run UpdateDgvHeaders on the
            ' UI thread after the current binding work completes.
            Dim method As Action =
                Async Sub()
                    ' Delay briefly to allow other binding work to complete.
                    ' Do NOT use ConfigureAwait(False) here — the continuation
                    ' must run on the UI thread because UpdateDgvHeaders
                    ' accesses control properties.
                    Await Task.Delay(millisecondsDelay:=100)
                    Try
                        Me.UpdateDgvHeaders(dgv)
                    Catch
                        ' Swallow exceptions here to avoid crashing the UI thread
                        ' during layout/binding races; failures are benign.
                    End Try
                End Sub

            dgv.BeginInvoke(method)
        Finally
            ' Ensure every BindingStarted is matched with BindingFinished even if
            ' the post-binding formatting/updates throw. Swallow exceptions from
            ' BindingFinished to avoid impacting the UI thread.
            Try
                Me.BindingFinished(dgv)
            Catch
                Debugger.Break()
            End Try
        End Try
    End Sub

    ''' <summary>
    '''  Handles the <see cref="DataGridView.DataError"/> event
    '''  for all DataGridViews in the form. This event is raised when an
    '''  exception occurs during data operations such as
    '''  formatting, parsing, or committing a cell headerText.
    '''  The handler currently stops execution for debugging purposes.
    ''' </summary>
    ''' <param name="sender">
    '''  The source of the event, a <see cref="DataGridView"/> control.
    ''' </param>
    ''' <param name="e">
    '''  A <see cref="DataGridViewDataErrorEventArgs"/> that contains the event data,
    '''  including the exception and context.
    ''' </param>
    ''' <remarks>
    '''  This method is intended for debugging and should be updated to provide
    '''  user-friendly error handling in production.
    ''' </remarks>
    Private Sub Dgv_DataError(sender As Object, e As DataGridViewDataErrorEventArgs) Handles _
        DgvActiveInsulin.DataError,
        DgvAutoBasalDelivery.DataError,
        DgvAutoModeStatus.DataError,
        DgvPumpBannerState.DataError,
        DgvBasal.DataError,
        DgvBasalPerHour.DataError,
        DgvCalibration.DataError,
        DgvCareLinkUsers.DataError,
        DgvCurrentUser.DataError,
        DgvInsulin.DataError,
        DgvLastAlarm.DataError,
        DgvLastSG.DataError,
        DgvLimits.DataError,
        DgvLowGlucoseSuspended.DataError,
        DgvMeal.DataError,
        DgvBgReadings.DataError,
        DgvSGs.DataError,
        DgvSummary.DataError,
        DgvTherapyAlgorithmState.DataError,
        DgvTimeChange.DataError

        Dim dgv As DataGridView = CType(sender, DataGridView)
        ' Log the error (to file, event log, etc.)
        Dim message As String =
            $"DataError in {dgv.Name}: {e.Exception.Message}"
        Debug.WriteLine(message)

        ' Show a user-friendly message
        Dim dgvName As String = dgv.Name.Remove(s:="dgv")
        Dim text As String =
            $"An error {e.Exception.Message} occurred while processing {dgvName}. " &
            $"Please check your data and try again."
        MessageBox.Show(
            text,
            caption:="Input Error",
            buttons:=MessageBoxButtons.OK,
            icon:=MessageBoxIcon.Warning)

        Debug.WriteLine(message:=$"Context: {e.Context}")

        ' Prevent the exception from being thrown again
        e.ThrowException = False
        Debugger.Break()
    End Sub

    ''' <summary>
    '''  Handles the <see cref="DataGridView.CellContextMenuStripNeeded"/> event
    '''  for multiple <see cref="DataGridView"/>. Assigns the context menu
    '''  for copying data if the row index is valid.
    ''' </summary>
    ''' <param name="sender">The DataGridView control.</param>
    ''' <param name="e">
    '''  A <see cref="DataGridViewCellContextMenuStripNeededEventArgs"/> containing
    '''  event data.
    ''' </param>
    ''' <remarks>
    '''  Sets the context menu for copying data.
    ''' </remarks>
    Private Sub DgvCellContextMenuStripNeededWithExcel(
        sender As Object,
        e As DataGridViewCellContextMenuStripNeededEventArgs) Handles _
            DgvActiveInsulin.CellContextMenuStripNeeded,
            DgvAutoBasalDelivery.CellContextMenuStripNeeded,
            DgvAutoModeStatus.CellContextMenuStripNeeded,
            DgvPumpBannerState.CellContextMenuStripNeeded,
            DgvBasal.CellContextMenuStripNeeded,
            DgvBasalPerHour.CellContextMenuStripNeeded,
            DgvCalibration.CellContextMenuStripNeeded,
            DgvCareLinkUsers.CellContextMenuStripNeeded,
            DgvCurrentUser.CellContextMenuStripNeeded,
            DgvInsulin.CellContextMenuStripNeeded,
            DgvLastAlarm.CellContextMenuStripNeeded,
            DgvLastSG.CellContextMenuStripNeeded,
            DgvLimits.CellContextMenuStripNeeded,
            DgvLowGlucoseSuspended.CellContextMenuStripNeeded,
            DgvMeal.CellContextMenuStripNeeded,
            DgvBgReadings.CellContextMenuStripNeeded,
            DgvSGs.CellContextMenuStripNeeded,
            DgvSummary.CellContextMenuStripNeeded,
            DgvTherapyAlgorithmState.CellContextMenuStripNeeded,
            DgvTimeChange.CellContextMenuStripNeeded

        If e.RowIndex >= 0 Then
            e.ContextMenuStrip = Me.DgvCopyWithExcelMenuStrip
        End If
    End Sub

#Region "ContextMenuStrip Menu Events"

    Private WithEvents DgvCopyWithExcelMenuStrip As New ContextMenuStrip
    Friend WithEvents DgvCopyWithoutExcelMenuStrip As New ContextMenuStrip

    ''' <summary>
    '''  Handles the <see cref="DgvCopyWithExcelMenuStrip.Opening"/> event
    '''  for the copy-with-Excel context menu.
    '''  Populates the context menu with options to copy data with or without headers,
    '''  or save to Excel.
    ''' </summary>
    ''' <param name="sender">The context menu strip.</param>
    ''' <param name="e">A <see cref="CancelEventArgs"/> containing event data.</param>
    Private Sub DgvCopyWithExcelMenuStrip_Opening(sender As Object, e As CancelEventArgs) _
        Handles DgvCopyWithExcelMenuStrip.Opening

        ' Acquire references to the owning control and item.
        Dim mnuStrip As ContextMenuStrip = CType(sender, ContextMenuStrip)
        mnuStrip.Tag = CType(mnuStrip.SourceControl, DataGridView)

        ' Clear the ContextMenuStrip control's Items collection.
        mnuStrip.Items.Clear()

        ' Populate the ContextMenuStrip control with its default items.
        mnuStrip.Items.Add(
            text:="Copy without Header",
            image:=My.Resources.Copy,
            onClick:=AddressOf CopyToClipboardWithoutHeaders)
        mnuStrip.Items.Add(
            text:="Copy with Header",
            image:=My.Resources.Copy,
            onClick:=AddressOf CopyToClipboardWithHeaders)
        mnuStrip.Items.Add(
            text:="Save To Excel",
            image:=My.Resources.ExportData,
            onClick:=AddressOf CopyDataToExcel)

        ' Set Cancel to false.
        ' It is optimized to true based on empty key.
        e.Cancel = False
    End Sub

    ''' <summary>
    '''  Handles the <see cref="DgvCopyWithExcelMenuStrip.Opening"/> event
    '''  for the copy-without-Excel context menu.
    '''  Populates the context menu with options to copy selected cells with
    '''  or without headers.
    ''' </summary>
    ''' <param name="sender">The context menu strip.</param>
    ''' <param name="e">A <see cref="CancelEventArgs"/> containing event data.</param>
    Private Sub DgvCopyWithoutExcelMenuStrip_Opening(sender As Object, e As CancelEventArgs) _
        Handles DgvCopyWithoutExcelMenuStrip.Opening

        ' Acquire references to the owning control and item.
        Dim mnuStrip As ContextMenuStrip = CType(sender, ContextMenuStrip)
        mnuStrip.Tag = CType(Me.DgvCopyWithExcelMenuStrip.SourceControl, DataGridView)

        ' Clear the ContextMenuStrip control's Items collection.
        mnuStrip.Items.Clear()

        ' Populate the ContextMenuStrip control with its default items.
        mnuStrip.Items.Add(
            text:="Copy Selected Cells without headers",
            image:=My.Resources.Copy,
            onClick:=AddressOf CopySelectedCellsToClipboardNoHeaders)
        mnuStrip.Items.Add(
            text:="Copy Selected Cells with Header",
            image:=My.Resources.Copy,
            onClick:=AddressOf CopySelectedCellsToClipboardWithHeaders)

        ' Set Cancel to false.
        ' It is optimized to true based on empty key.
        e.Cancel = False
    End Sub

#End Region 'ContextMenuStrip Events

#End Region ' DGV Global Event Helper

#Region "Dgv Active Insulin Events"

    ''' <summary>
    '''  Handles the <see cref="DataGridView.CellFormatting"/> event
    '''  for the <see cref="DgvActiveInsulin"/> DataGridView.
    ''' </summary>
    ''' <param name="sender">
    '''  The source of the event, a <see cref="DataGridView"/> control.
    ''' </param>
    ''' <param name="e">
    '''  A <see cref="DataGridViewCellFormattingEventArgs"/> that contains the event data.
    ''' </param>
    Private Sub DgvActiveInsulin_CellFormatting(sender As Object, e As DataGridViewCellFormattingEventArgs) _
        Handles DgvActiveInsulin.CellFormatting

        Dim dgv As DataGridView = CType(sender, DataGridView)
        Dim columnName As String = Nothing
        If Not DgvCellFormattingValidate(dgv, e, columnName) Then Return
        Try
            Select Case columnName
                Case NameOf(ActiveInsulin.Amount)
                    If e.Value.ToString = "-1" Then
                        e.Value = $"Active Insulin Estimate {_latestActiveInsulin:N3} U"
                        dgv.CellFormattingBasal(e)
                    Else
                        dgv.CellFormattingBasal(e, TrailingText:=" U")
                    End If
                    e.CellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter

                Case NameOf(ActiveInsulin.DateTimeAsString)
                    e.CellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter
                    dgv.CellFormattingDefault(e)

                Case NameOf(ActiveInsulin.DateTime)
                    e.CellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter
                    dgv.CellFormattingDateTime(e)

                Case NameOf(ActiveInsulin.Precision)
                    dgv.CellFormattingDefault(e)

                Case NameOf(ActiveInsulin.Kind),
                     NameOf(ActiveInsulin.Version)
                    dgv.CellFormattingDefault(e)

                Case NameOf(ActiveInsulin.Filler)
                    ' Ignore filler column for formatting; no action needed.

                Case Else
                    dgv.CellFormattingDefault(e)
            End Select
            e.FormattingApplied = True
        Catch ex As Exception
            Debugger.Break()
        End Try
    End Sub

    ''' <summary>
    '''  Handles the <see cref="DataGridView.ColumnAdded"/> event
    '''  for the <see cref="DgvActiveInsulin"/> DataGridView.
    '''  This event is raised when a new column is added to the <see cref="DataGridView"/>.
    '''  It sets the properties of the newly added column,
    '''  such as sort mode, visibility, and cell style.
    ''' </summary>
    ''' <param name="sender">
    '''  The source of the event, a <see cref="DataGridView"/> control.
    ''' </param>
    ''' <param name="e">
    '''  A <see cref="DataGridViewColumnEventArgs"/> that contains the event data.
    ''' </param>
    Private Sub DgvActiveInsulin_ColumnAdded(sender As Object, e As DataGridViewColumnEventArgs) _
        Handles DgvActiveInsulin.ColumnAdded

        Dim dgv As DataGridView = CType(sender, DataGridView)
        ' No-op placeholder edit.
        With e.Column
            .SortMode = NotSortable
            e.DgvColumnAdded(
                cellStyle:=GetCellStyle(Of ActiveInsulin)(.Name),
                forceReadOnly:=True,
                CType(dgv.DataSource, DataTable).Columns(.Index).Caption)
        End With
    End Sub

    ''' <summary>
    '''  Handles the <see cref="DataGridView.DataBindingComplete"/> event for the
    '''  <see cref="DgvCalibration"/> DataGridView.
    '''  This event is raised when the data binding operation is complete.
    '''  It applies display names to the columns and clears any selection in the DataGridView.
    ''' </summary>
    ''' <param name="sender">The source of the event.</param>
    ''' <param name="e">
    '''  A <see cref="DataGridViewBindingCompleteEventArgs"/> that contains the event data.
    ''' </param>
    Private Sub DgvActiveInsulin_DataBindingComplete(sender As Object, e As DataGridViewBindingCompleteEventArgs) _
        Handles DgvActiveInsulin.DataBindingComplete

        Dim dgv As DataGridView = CType(sender, DataGridView)
        ' Ensure per-grid hiding is applied immediately after binding
        HideDataGridViewColumnsByName(Of ActiveInsulin)(dgv)
        dgv.ApplyDisplayNames(Of ActiveInsulin)()
        dgv.ClearSelection()
        ' Signal that this binding finished so the form can clear busy cursor when all done.
        Me.BindingFinished(dgv)
    End Sub

#End Region ' Dgv Active Insulin Events

#Region "Dgv Auto Basal Delivery (Basal) Events"

    ''' <summary>
    '''  Handles the <see cref="DataGridView.CellFormatting"/> event
    '''  for the <see cref="DgvAutoBasalDelivery"/> DataGridView.
    ''' </summary>
    ''' <param name="sender">
    '''  The source of the event, a <see cref="DataGridView"/> control.
    ''' </param>
    ''' <param name="e">
    '''  A <see cref="DataGridViewCellFormattingEventArgs"/> that contains the event data.
    ''' </param>
    Private Sub DgvAutoBasalDelivery_CellFormatting(sender As Object, e As DataGridViewCellFormattingEventArgs) _
        Handles DgvAutoBasalDelivery.CellFormatting

        Dim dgv As DataGridView = CType(sender, DataGridView)
        Dim columnName As String = Nothing
        If Not DgvCellFormattingValidate(dgv, e, columnName) Then Return
        Try
            Select Case columnName
                Case NameOf(AutoBasalDelivery.RecordNumber)
                    e.CellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter
                    dgv.CellFormattingDefault(e)

                Case NameOf(AutoBasalDelivery.DisplayTimeAsString),
                     NameOf(AutoBasalDelivery.TimestampAsString)
                    e.CellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter
                    dgv.CellFormattingDefault(e)

                Case NameOf(AutoBasalDelivery.DisplayTime),
                     NameOf(AutoBasalDelivery.Timestamp)
                    e.CellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter
                    dgv.CellFormattingDateTime(e)

                Case NameOf(AutoBasalDelivery.BolusAmount)
                    If dgv.CellFormattingSingleValue(e, digits:=3).IsMinBasal Then
                        dgv.CellFormattingApplyColor(e, textColor:=Color.Red)
                    Else
                        dgv.CellFormattingDefault(e)
                    End If

                Case NameOf(AutoBasalDelivery.MaxAutoBasalRate)
                    dgv.CellFormattingBasal(e)

                Case NameOf(AutoBasalDelivery.Filler)
                    ' Ignore filler column for formatting; no action needed.

                Case Else
                    dgv.CellFormattingDefault(e)
            End Select
        Catch ex As Exception
            Debugger.Break()
        End Try
    End Sub

    ''' <summary>
    '''  Handles the <see cref="DataGridView.ColumnAdded"/> event
    '''  for the <see cref="DgvAutoBasalDelivery"/> DataGridView.
    '''  This event is raised when a new column is added to the DataGridView.
    '''  It sets the properties of the newly added column, such as sort mode,
    '''  visibility, and cell style.
    ''' </summary>
    ''' <param name="sender">
    '''  The source of the event, a <see cref="DataGridView"/> control.
    ''' </param>
    ''' <param name="e">
    '''  A <see cref="DataGridViewColumnEventArgs"/> that contains the event data.
    ''' </param>
    Private Sub DgvAutoBasalDelivery_ColumnAdded(sender As Object, e As DataGridViewColumnEventArgs) _
        Handles DgvAutoBasalDelivery.ColumnAdded

        Dim dgv As DataGridView = CType(sender, DataGridView)
        With e.Column
            e.Column.SortMode = NotSortable
            ' Column visibility is handled centrally (HideDataGridViewColumnsByName)
            ' to avoid duplicated/hard-to-maintain visibility logic.
            e.DgvColumnAdded(
                cellStyle:=GetCellStyle(Of AutoBasalDelivery)(.Name),
                forceReadOnly:=True,
                CType(dgv.DataSource, DataTable).Columns(.Index).Caption)
        End With
    End Sub

    ''' <summary>
    '''  Handles the <see cref="DataGridView.DataBindingComplete"/> event for
    '''  the <see cref="DgvAutoBasalDelivery"/> DataGridView.
    '''  This event is raised when the data binding operation is complete.
    '''  It applies display names to the columns and clears any selection in the DataGridView.
    ''' </summary>
    ''' <param name="sender">The source of the event.</param>
    '''  The source of the event, a <see cref="DataGridView"/> control.
    ''' </param>
    ''' <param name="e">
    '''  A <see cref="DataGridViewBindingCompleteEventArgs"/> that contains the event data.
    ''' </param>
    Private Sub DgvAutoBasalDelivery_DataBindingComplete(sender As Object, e As DataGridViewBindingCompleteEventArgs) _
        Handles DgvAutoBasalDelivery.DataBindingComplete

        Dim dgv As DataGridView = CType(sender, DataGridView)
        ' Ensure per-grid hiding is applied immediately after binding
        HideDataGridViewColumnsByName(Of AutoBasalDelivery)(dgv)
        dgv.ApplyDisplayNames(Of AutoBasalDelivery)()
        dgv.ClearSelection()
        ' Signal that this binding finished so the form can clear busy cursor when all done.
        Me.BindingFinished(dgv)
    End Sub

#End Region ' Dgv Auto Basal Delivery (Basal) Events

#Region "Dgv AutoMode Status Events"

    ''' <summary>
    '''  Handles the <see cref="DataGridView.ColumnAdded"/> event
    '''  for the <see cref="DgvAutoModeStatus"/> DataGridView.
    '''  This event is raised when a new column is added to the DataGridView.
    '''  It sets the properties of the newly added column, such as sort mode,
    '''  visibility, and cell style.
    ''' </summary>
    ''' <param name="sender">
    '''  The source of the event, a <see cref="DataGridView"/> control.
    ''' </param>
    ''' <param name="e">
    '''  A <see cref="DataGridViewColumnEventArgs"/> that contains the event data.
    ''' </param>
    Private Sub DgvAutoModeStatus_CellFormatting(sender As Object, e As DataGridViewCellFormattingEventArgs) _
        Handles DgvAutoModeStatus.CellFormatting

        Dim dgv As DataGridView = CType(sender, DataGridView)
        If e.ColumnIndex < 0 OrElse e.ColumnIndex >= dgv.Columns.Count Then Return
        Dim columnName As String = dgv.Columns(index:=e.ColumnIndex).Name
        If Not dgv.Columns.Contains(columnName) Then Return
        Try
            Select Case columnName
                Case NameOf(AutoModeStatus.RecordNumber)
                    e.CellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter
                    dgv.CellFormattingDefault(e)

                Case NameOf(AutoModeStatus.DisplayTime),
                     NameOf(AutoModeStatus.Timestamp)
                    dgv.CellFormattingDateTime(e)

                Case NameOf(AutoModeStatus.DisplayTimeAsString),
                     NameOf(AutoModeStatus.TimestampAsString),
                     NameOf(AutoModeStatus.AutoModeOn)
                    e.CellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter
                    dgv.CellFormattingDefault(e)

                Case NameOf(AutoModeStatus.Kind),
                     NameOf(AutoModeStatus.Type)
                    dgv.CellFormattingDefault(e)

                Case NameOf(AutoModeStatus.Filler)
                    ' ignore filler column for formatting; no action needed.

                Case Else
                    dgv.CellFormattingDefault(e)
            End Select
        Catch ex As Exception
            Debugger.Break()
        End Try
    End Sub

    Private Sub DgvAutoModeStatus_ColumnAdded(sender As Object, e As DataGridViewColumnEventArgs) _
        Handles DgvAutoModeStatus.ColumnAdded

        Dim dgv As DataGridView = CType(sender, DataGridView)
        With e.Column
            e.Column.SortMode = NotSortable
            ' Column visibility is handled centrally (HideDataGridViewColumnsByName)
            e.DgvColumnAdded(cellStyle:=GetCellStyle(Of AutoModeStatus)(.Name),
                             forceReadOnly:=True,
                             CType(dgv.DataSource, DataTable).Columns(.Index).Caption)
        End With
    End Sub

    ''' <summary>
    '''  Handles the <see cref="DataGridView.DataBindingComplete"/> event
    '''  for the <see cref="DgvAutoModeStatus"/> DataGridView.
    '''  This event is raised when the data binding operation is complete.
    '''  It applies display names to the columns and clears any selection in the DataGridView.
    ''' </summary>
    ''' <param name="sender">The source of the event.</param>
    '''  The source of the event, a <see cref="DataGridView"/> control.
    ''' </param>
    ''' <param name="e">
    '''  A <see cref="DataGridViewBindingCompleteEventArgs"/> that contains the event data.
    ''' </param>
    Private Sub DgvAutoModeStatus_DataBindingComplete(sender As Object, e As DataGridViewBindingCompleteEventArgs) _
        Handles DgvAutoModeStatus.DataBindingComplete

        Dim dgv As DataGridView = CType(sender, DataGridView)
        ' Ensure per-grid hiding is applied immediately after binding
        HideDataGridViewColumnsByName(Of AutoModeStatus)(dgv)
        dgv.ApplyDisplayNames(Of AutoModeStatus)()
        dgv.ClearSelection()
        ' Signal that this binding finished so the form can clear busy cursor when all done.
        Me.BindingFinished(dgv)
    End Sub

#End Region ' Dgv AutoMode Status Events

#Region "Dgv Basal Events"

    ''' <summary>
    '''  Handles the <see cref="DataGridView.ColumnAdded"/> event
    '''  for the <see cref="DgvBasal"/> DataGridView.
    '''  This event is raised when a new column is added to the DataGridView.
    '''  It sets the properties of the newly added column, such as sort mode,
    '''  visibility, and cell style.
    ''' </summary>
    ''' <param name="sender">
    '''  The source of the event, a <see cref="DataGridView"/> control.
    ''' </param>
    ''' <param name="e">
    '''  A <see cref="DataGridViewColumnEventArgs"/> that contains the event data.
    ''' </param>
    Private Sub DgvBasal_CellFormatting(sender As Object, e As DataGridViewCellFormattingEventArgs) _
        Handles DgvBasal.CellFormatting

        Dim dgv As DataGridView = CType(sender, DataGridView)
        If e.ColumnIndex < 0 OrElse e.ColumnIndex >= dgv.Columns.Count Then Return
        Dim columnName As String = dgv.Columns(index:=e.ColumnIndex).Name
        If Not dgv.Columns.Contains(columnName) Then Return
        Try
            Select Case columnName
                Case NameOf(Basal.ActiveBasalPattern)
                    e.CellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter
                    dgv.CellFormattingToTitle(e)

                Case NameOf(Basal.BasalRate),
                     NameOf(Basal.TempBasalRate)
                    e.CellStyle.Alignment = DataGridViewContentAlignment.MiddleRight
                    dgv.CellFormattingBasal(e)

                Case NameOf(Basal.PresetTempName),
                     NameOf(Basal.TempBasalName),
                     NameOf(Basal.TempBasalType)
                    e.CellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter
                    If e.Value.ToString.EqualsNoCase("NA") Then
                        e.Value = "N/A"
                        dgv.CellFormattingDefault(e)
                    Else
                        dgv.CellFormattingToTitle(e)
                    End If

                Case NameOf(Basal.TempBasalPercentage)
                    e.CellStyle.Alignment = DataGridViewContentAlignment.MiddleRight
                    If e.Value.ToString = "0" Then
                        e.Value = EmptyString
                        e.FormattingApplied = True
                    Else
                        dgv.CellFormattingSingleValue(e, digits:=0, TrailingText:=" %")
                    End If

                Case NameOf(Basal.TempBasalDurationRemaining)
                    e.CellStyle.Alignment = DataGridViewContentAlignment.MiddleRight
                    dgv.CellFormattingInteger(e, message:=" minutes")

                Case NameOf(Basal.Filler)
                    ' ignore filler column for formatting; no action needed.

                Case Else
                    dgv.CellFormattingDefault(e)
            End Select
        Catch ex As Exception
            Debugger.Break()
        End Try
    End Sub

    Private Sub DgvBasal_ColumnAdded(sender As Object, e As DataGridViewColumnEventArgs) _
        Handles DgvBasal.ColumnAdded

        Dim dgv As DataGridView = CType(sender, DataGridView)
        With e.Column
            ' Column visibility is handled centrally (HideDataGridViewColumnsByName)
            .SortMode = NotSortable
            e.DgvColumnAdded(
                cellStyle:=GetCellStyle(Of Basal)(.Name),
                forceReadOnly:=True,
                CType(dgv.DataSource, DataTable).Columns(.Index).Caption)
        End With
    End Sub

    ''' <summary>
    '''  Handles the <see cref="DataGridView.DataBindingComplete"/> event
    '''  for the <see cref="DgvBasal"/> DataGridView.
    '''  This event is raised when the data binding operation is complete.
    '''  It applies display names to the columns and clears any selection in the DataGridView.
    ''' </summary>
    ''' <param name="sender">The source of the event.</param>
    ''' <param name="e">
    '''  A <see cref="DataGridViewBindingCompleteEventArgs"/> that contains the event data.
    ''' </param>
    Private Sub DgvBasal_DataBindingComplete(sender As Object, e As DataGridViewBindingCompleteEventArgs) _
        Handles DgvBasal.DataBindingComplete

        Dim dgv As DataGridView = CType(sender, DataGridView)
        ' Ensure per-grid hiding is applied immediately after binding
        HideDataGridViewColumnsByName(Of Basal)(dgv)
        dgv.ApplyDisplayNames(Of Basal)()
        dgv.ClearSelection()
        ' Signal that this binding finished so the form can clear busy cursor when all done.
        Me.BindingFinished(dgv)
    End Sub

#End Region ' Dgv Basal Events

#Region "Dgv Basal Per Hour Events"

    ''' <summary>
    '''  Handles the <see cref="DataGridView.ColumnAdded"/> event
    '''  for the <see cref="DgvBasalPerHour"/> DataGridView.
    '''  This event is raised when a new column is added to the DataGridView.
    '''  It sets the properties of the newly added column, such as sort mode,
    '''  visibility, and cell style.
    ''' </summary>
    ''' <param name="sender">
    '''  The source of the event, a <see cref="DataGridView"/> control.
    ''' </param>
    ''' <param name="e">
    '''  A <see cref="DataGridViewColumnEventArgs"/> that contains the event data.
    ''' </param>
    Private Sub DgvBasalPerHour_CellFormatting(sender As Object, e As DataGridViewCellFormattingEventArgs) _
        Handles DgvBasalPerHour.CellFormatting

        Dim dgv As DataGridView = CType(sender, DataGridView)
        Dim columnName As String = Nothing
        If Not DgvCellFormattingValidate(dgv, e, columnName) Then Return
        Try
            Select Case columnName
                Case NameOf(BasalPerHour.BasalRate),
                     NameOf(BasalPerHour.BasalRate2)
                    dgv.CellFormattingBasal(e, TrailingText:=" U/h")
                    e.CellStyle.Font = s_font12Mono

                Case NameOf(BasalPerHour.Hour),
                     NameOf(BasalPerHour.Hour2)
                    Dim hour As Integer =
                        TimeSpan.FromHours(CInt(e.Value)).Hours
                    Dim time As New Date(year:=1,
                                         month:=1,
                                         day:=1,
                                         hour,
                                         minute:=0,
                                         second:=0)
                    e.Value = time.ToString(format:=TimeWithoutMinuteFormat).
                                   Trim.
                                   PadLeft(totalWidth:=6).
                                   PadRight(totalWidth:=7)
                    e.CellStyle.Font = s_font12Mono
                    e.CellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter

                Case NameOf(BasalPerHour.Filler)
                    ' Ignore filler column for formatting; no action needed.

                Case Else
                    dgv.CellFormattingDefault(e)

            End Select
        Catch ex As Exception
            Debugger.Break()
        End Try
    End Sub

    Private Sub DgvBasalPerHour_ColumnAdded(sender As Object, e As DataGridViewColumnEventArgs) _
        Handles DgvBasalPerHour.ColumnAdded

        Dim dgv As DataGridView = CType(sender, DataGridView)
        With e.Column
            .SortMode = NotSortable
            e.DgvColumnAdded(
                cellStyle:=GetCellStyle(Of BasalPerHour)(.Name),
                forceReadOnly:=True,
                CType(dgv.DataSource, DataTable).Columns(.Index).Caption)
            If .DataPropertyName = NameOf(BasalPerHour.Filler) Then
                .HeaderText = String.Empty
            End If
        End With
    End Sub

#End Region ' Dgv Basal Per Hour Events

#Region "Dgv Bg Readings Events"

    ''' <summary>
    '''  Handles the <see cref="DataGridView.ColumnAdded"/> event
    '''  for the <see cref="DgvBgReadings"/> DataGridView.
    '''  This event is raised when a new column is added to the DataGridView.
    '''  It sets the properties of the newly added column, such as sort mode,
    '''  visibility, and cell style.
    ''' </summary>
    ''' <param name="sender">
    '''  The source of the event, a <see cref="DataGridView"/> control.
    ''' </param>
    ''' <param name="e">
    '''  A <see cref="DataGridViewCellFormattingEventArgs"/> that contains the event data.
    ''' </param>
    Private Sub DgvBgReadings_CellFormatting(sender As Object, e As DataGridViewCellFormattingEventArgs) _
        Handles DgvBgReadings.CellFormatting

        Dim dgv As DataGridView = CType(sender, DataGridView)
        Dim columnName As String = Nothing
        If Not DgvCellFormattingValidate(dgv, e, columnName) Then Return
        Try
            Select Case columnName
                Case NameOf(BgReading.RecordNumber)
                    e.CellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter
                    dgv.CellFormattingDefault(e)

                Case NameOf(BgReading.DisplayTimeAsString),
                     NameOf(BgReading.TimestampAsString)
                    e.CellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter
                    dgv.CellFormattingDefault(e)

                Case NameOf(BgReading.DisplayTime),
                     NameOf(BgReading.Timestamp)
                    dgv.CellFormattingDateTime(e)

                Case NameOf(BgReading.UnitValue),
                     NameOf(BgReading.UnitValueMgdL),
                     NameOf(BgReading.UnitValueMmolL)
                    Const partialKey As String = NameOf(BgReading.UnitValue)
                    e.CellStyle.Alignment = DataGridViewContentAlignment.MiddleRight
                    dgv.CellFormattingSg(e, partialKey)

                Case NameOf(BgReading.BgUnits)
                    e.CellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter
                    e.Value = MapUnitString(key:=Convert.ToString(e.Value))
                    dgv.CellFormattingDefault(e)

                Case NameOf(BgReading.UnitValue),
                     NameOf(BgReading.UnitValueMgdL),
                     NameOf(BgReading.UnitValueMmolL)

                    Const partialKey As String = NameOf(BgReading.UnitValue)
                    e.CellStyle.Alignment = DataGridViewContentAlignment.MiddleRight
                    dgv.CellFormattingSg(e, partialKey)

                Case NameOf(BgReading.Kind),
                     NameOf(BgReading.Type)
                    dgv.CellFormattingDefault(e)

                Case NameOf(BgReading.Filler)
                    ' Ignore filler column for formatting; no action needed.

                Case Else
                    dgv.CellFormattingDefault(e)
            End Select
        Catch ex As Exception
            Debugger.Break()
        End Try
    End Sub

    Private Sub DgvBgReadings_ColumnAdded(sender As Object, e As DataGridViewColumnEventArgs) _
        Handles DgvBgReadings.ColumnAdded

        Dim dgv As DataGridView = CType(sender, DataGridView)
        With e.Column
            ' Column visibility is handled centrally (HideDataGridViewColumnsByName)
            .SortMode = NotSortable
            e.DgvColumnAdded(
                cellStyle:=GetCellStyle(Of BgReading)(.Name),
                forceReadOnly:=True,
                CType(dgv.DataSource, DataTable).Columns(.Index).Caption)
        End With
    End Sub

    ''' <summary>
    '''  Handles the <see cref="DataGridView.DataBindingComplete"/>
    '''  event for the <see cref="DgvBgReadings"/> DataGridView.
    '''  This event is raised when the data binding operation is complete.
    '''  It applies display names to the columns and clears any selection in the DataGridView.
    ''' </summary>
    ''' <param name="sender">The source of the event.</param>
    ''' <param name="e">A <see cref="DataGridViewBindingCompleteEventArgs"/> that contains the event data.</param>
    Private Sub DgvBgReadings_DataBindingComplete(sender As Object, e As DataGridViewBindingCompleteEventArgs) _
        Handles DgvBgReadings.DataBindingComplete

        Dim dgv As DataGridView = CType(sender, DataGridView)
        ' Ensure per-grid hiding is applied immediately after binding
        HideDataGridViewColumnsByName(Of BgReading)(dgv)
        dgv.ApplyDisplayNames(Of BgReading)()
        dgv.ClearSelection()
        ' Signal that this binding finished so the form can clear busy cursor when all done.
        Me.BindingFinished(dgv)
    End Sub

#End Region ' Dgv Bg Readings Events

#Region "Dgv Calibration Events"

    ''' <summary>
    '''  Handles the <see cref="DataGridView.ColumnAdded"/> event
    '''  for the <see cref="DgvCalibration"/> DataGridView.
    '''  This event is raised when a new column is added to the DataGridView.
    '''  It sets the column properties such as SortMode, visibility,
    '''  cell style, and caption.
    ''' </summary>
    ''' <param name="sender">
    '''  The source of the event, a <see cref="DataGridView"/> control.
    ''' </param>
    ''' <param name="e">
    '''  A <see cref="DataGridViewColumnEventArgs"/> that contains the event data.
    ''' </param>
    Private Sub DgvCalibration_CellFormatting(sender As Object, e As DataGridViewCellFormattingEventArgs) _
        Handles DgvCalibration.CellFormatting

        Dim dgv As DataGridView = CType(sender, DataGridView)
        Dim columnName As String = Nothing
        If Not DgvCellFormattingValidate(dgv, e, columnName) Then Return
        Try
            Select Case columnName
                Case NameOf(Calibration.RecordNumber)
                    e.CellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter
                    dgv.CellFormattingDefault(e)

                Case NameOf(Calibration.BgUnits)
                    Dim key As String = Convert.ToString(e.Value)
                    e.CellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter
                    e.Value = MapUnitString(key)
                    dgv.CellFormattingDefault(e)

                Case NameOf(Calibration.DisplayTime),
                     NameOf(Calibration.Timestamp)
                    dgv.CellFormattingDateTime(e)

                Case NameOf(Calibration.UnitValue),
                     NameOf(Calibration.UnitValueMgdL),
                     NameOf(Calibration.UnitValueMmolL)
                    e.CellStyle.Alignment = DataGridViewContentAlignment.MiddleRight
                    Const partialKey As String = NameOf(Calibration.UnitValue)
                    dgv.CellFormattingSg(e, partialKey)

                Case NameOf(Calibration.DisplayTimeAsString),
                     NameOf(Calibration.TimestampAsString)
                    e.CellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter
                    dgv.CellFormattingDefault(e)

                Case NameOf(Calibration.CalibrationSuccess)
                    dgv.CellFormattingSingleWord(e)

                Case NameOf(Calibration.Kind),
                     NameOf(Calibration.Type)
                    dgv.CellFormattingDefault(e)

                Case NameOf(Calibration.Filler)
                    ' Ignore filler column for formatting; no action needed.

                Case Else
                    dgv.CellFormattingDefault(e)
            End Select
        Catch ex As Exception
            Debugger.Break()
        End Try
    End Sub

    Private Sub DgvCalibration_ColumnAdded(sender As Object, e As DataGridViewColumnEventArgs) _
        Handles DgvCalibration.ColumnAdded

        Dim dgv As DataGridView = CType(sender, DataGridView)
        With e.Column
            .SortMode = NotSortable
            e.DgvColumnAdded(cellStyle:=GetCellStyle(Of Calibration)(.Name),
                             forceReadOnly:=True,
                             CType(dgv.DataSource, DataTable).Columns(.Index).Caption)
        End With
    End Sub

    ''' <summary>
    '''  Handles the <see cref="DataGridView.DataBindingComplete"/> event
    '''  for the <see cref="DgvCalibration"/> DataGridView.
    '''  This event is raised when the data binding operation is complete.
    '''  It applies display names to the columns and clears any selection in the DataGridView.
    ''' </summary>
    ''' <param name="sender">The source of the event.</param>
    ''' <param name="e">A <see cref="DataGridViewBindingCompleteEventArgs"/> that contains the event data.</param>
    Private Sub DgvCalibration_DataBindingComplete(sender As Object, e As DataGridViewBindingCompleteEventArgs) _
        Handles DgvCalibration.DataBindingComplete

        Dim dgv As DataGridView = CType(sender, DataGridView)
        ' Ensure per-grid hiding is applied immediately after binding
        HideDataGridViewColumnsByName(Of Calibration)(dgv)
        dgv.ApplyDisplayNames(Of Calibration)()
        dgv.ClearSelection()
        ' Signal that this binding finished so the form can clear busy cursor when all done.
        Me.BindingFinished(dgv)
    End Sub

#End Region ' Dgv CalibrationHelpers Events

#Region "Dgv CareLink™ Users Events"

    ''' <summary>
    '''  Handles the <see cref="DataGridView.CellBeginEdit"/> event
    '''  for the <see cref="DgvCareLinkUsers"/> DataGridView.
    '''  This event is raised when a cell enters edit mode.
    '''  Saves the current headerText of the cell being edited to the
    '''  DataGridView's <see cref="DataGridView.Tag"/> property.
    '''  This allows comparison with the new headerText after editing is complete,
    '''  for change detection or validation.
    ''' </summary>
    ''' <param name="sender">
    '''  The source of the event, a <see cref="DataGridView"/> control.
    ''' </param>
    ''' <param name="e">
    '''  A <see cref="DataGridViewCellCancelEventArgs"/> that contains the event data.
    ''' </param>
    Private Sub DgvCareLinkUsers_CellBeginEdit(sender As Object, e As DataGridViewCellCancelEventArgs) _
        Handles DgvCareLinkUsers.CellBeginEdit

        Dim dgv As DataGridView = CType(sender, DataGridView)
        'Here we save a current headerText of cell to some variable,
        'that later we can compare with a new headerText
        'For example using of dgv.Tag property
        If e.RowIndex >= 0 AndAlso e.ColumnIndex > 0 Then
            dgv.Tag = dgv.CurrentCell.Value.ToString
        End If

    End Sub

    ''' <summary>
    '''  Handles the <see cref="DataGridView.CellContentClick"/> event
    '''  for the <see cref="DgvCareLinkUsers"/> DataGridView.
    '''  This event is raised when a cell's content is clicked,
    '''  specifically for delete button cells.
    '''  It removes the corresponding user record from the data source and
    '''  updates the DataGridView.
    ''' </summary>
    ''' <param name="sender">
    '''  The source of the event, a <see cref="DataGridView"/> control.
    ''' </param>
    ''' <param name="e">
    '''  A <see cref="DataGridViewCellEventArgs"/> that contains the event data.
    ''' </param>
    Private Sub DgvCareLinkUsers_CellContentClick(sender As Object, e As DataGridViewCellEventArgs) _
        Handles DgvCareLinkUsers.CellContentClick

        Dim dgv As DataGridView = CType(sender, DataGridView)
        Dim cell As DataGridViewCell = dgv.Rows(index:=e.RowIndex).Cells(index:=e.ColumnIndex)
        Dim dgvDisableButtonCell As DataGridViewDisableButtonCell = TryCast(cell, DataGridViewDisableButtonCell)
        If dgvDisableButtonCell IsNot Nothing Then
            If Not dgvDisableButtonCell.Enabled Then
                Exit Sub
            End If

            dgv.DataSource = Nothing
            s_allUserSettingsData.RemoveAt(index:=e.RowIndex)
            dgv.DataSource = s_allUserSettingsData
            s_allUserSettingsData.SaveAllUserRecords()
        End If

    End Sub

    ''' <summary>
    '''  Handles the <see cref="DataGridView.CellEndEdit"/> event
    '''  for the <see cref="DgvCareLinkUsers"/> DataGridView.
    '''  This event is raised after a cell edit is completed.
    '''  Intended for post-edit logic, such as validation or saving changes.
    ''' </summary>
    ''' <param name="sender">
    '''  The source of the event, a <see cref="DataGridView"/> control.
    ''' </param>
    ''' <param name="e">
    '''  A <see cref="DataGridViewCellEventArgs"/> that contains the event data.
    ''' </param>
    Private Sub DgvCareLinkUsers_CellEndEdit(sender As Object, e As DataGridViewCellEventArgs) _
        Handles DgvCareLinkUsers.CellEndEdit

        Dim dgv As DataGridView = CType(sender, DataGridView)
        If e.RowIndex < 0 OrElse e.ColumnIndex <= 0 Then
            Exit Sub
        End If
        Try
            Dim currentValue As String = dgv.CurrentCell.Value.ToString
            If currentValue = dgv.Tag.ToString Then
                Exit Sub ' No change, exit early
            End If
            Dim userRecord As CareLinkUserDataRecord = s_allUserSettingsData(index:=e.RowIndex)
            Select Case dgv.Columns(index:=e.ColumnIndex).Name
                Case NameOf(CareLinkUserDataRecord.CareLinkUserName)
                    userRecord.CareLinkUserName = currentValue
                Case NameOf(CareLinkUserDataRecord.CareLinkPassword)
                    userRecord.CareLinkPassword = currentValue
                Case NameOf(CareLinkUserDataRecord.CountryCode)
                    userRecord.CountryCode = currentValue
                Case NameOf(CareLinkUserDataRecord.UseLocalTimeZone)
                    userRecord.UseLocalTimeZone = CBool(currentValue)
                Case Else
                    Exit Sub ' Unsupported column, exit early
            End Select
            s_allUserSettingsData.SaveAllUserRecords()
        Catch ex As Exception
            MessageBox.Show(text:=ex.DecodeException())
        End Try
    End Sub

    ''' <summary>
    '''  Handles the <see cref="DataGridView.ColumnAdded"/> event for the
    '''  <see cref="DgvCareLinkUsers"/> DataGridView.
    '''  Configures new columns, including sort mode, visibility, cell style, and caption.
    ''' </summary>
    ''' <param name="sender">
    '''  The source of the event, a <see cref="DataGridView"/> control.
    ''' </param>
    ''' <param name="e">
    '''  A <see cref="DataGridViewColumnEventArgs"/> that contains the event data.
    ''' </param>
    Private Sub DgvCareLinkUsers_CellFormatting(sender As Object, e As DataGridViewCellFormattingEventArgs) _
        Handles DgvCareLinkUsers.CellFormatting

        Dim dgv As DataGridView = CType(sender, DataGridView)
        Dim columnName As String = Nothing
        If Not DgvCellFormattingValidate(dgv, e, columnName) Then Return
        Try
            dgv.CellFormattingDefault(e)
        Catch ex As Exception
            Debugger.Break()
        End Try
    End Sub

    Private Sub DgvCareLinkUsers_CellPainting(sender As Object, e As DataGridViewCellPaintingEventArgs) _
            Handles DgvCareLinkUsers.CellPainting

        Dim dgv As DataGridView = DirectCast(sender, DataGridView)
        dgv.PaintDarkUserGridCell(e,
                                  isDarkMode:=Application.IsDarkModeEnabled,
                                  SystemInformation.HighContrast)
    End Sub

    ''' <summary>
    '''  Handles the <see cref="DataGridView.CellValidating"/> event
    '''  for the <see cref="DgvCareLinkUsers"/> DataGridView.
    '''  Used to validate cell values before committing changes.
    '''  Currently skips validation for the first column (index 0).
    ''' </summary>
    ''' <param name="sender">
    '''  The source of the event, a <see cref="DataGridView"/> control.
    ''' </param>
    ''' <param name="e">
    '''  A <see cref="DataGridViewCellValidatingEventArgs"/> that contains the event data.
    ''' </param>
    Private Sub DgvCareLinkUsers_CellValidating(sender As Object, e As DataGridViewCellValidatingEventArgs) _
        Handles DgvCareLinkUsers.CellValidating

        If e.ColumnIndex = 0 Then
            Exit Sub
        End If
    End Sub

    Private Sub DgvCareLinkUsers_ColumnAdded(sender As Object, e As DataGridViewColumnEventArgs) _
        Handles DgvCareLinkUsers.ColumnAdded

        Dim dgv As DataGridView = CType(sender, DataGridView)
        With e.Column
            .SortMode = NotSortable
            Dim headerText As String = dgv.Columns(.Index).HeaderText
            If String.IsNullOrWhiteSpace(value:=headerText) Then
                headerText = .DataPropertyName.Remove(s:="DgvCareLinkUsers")
            End If
            If headerText.ContainsNoCase(value:="DeleteRow") Then
                headerText = EmptyString
            Else
                If .Index > 0 AndAlso
                   String.IsNullOrWhiteSpace(value:= .DataPropertyName) AndAlso
                   String.IsNullOrWhiteSpace(value:=headerText) Then

                    .DataPropertyName = s_headerColumns(index:= .Index - 2)
                End If
            End If
            Dim forceReadOnly As Boolean
            If HideColumn(Of CareLinkUserDataRecord)(item:= .DataPropertyName) Then
                .Visible = False
            Else
                forceReadOnly = True
            End If
            Dim cellStyle As DataGridViewCellStyle = GetCellStyleForCareLinkUser(columnName:= .DataPropertyName)
            e.DgvColumnAdded(cellStyle, forceReadOnly, caption:=headerText)
        End With
    End Sub

    ''' <summary>
    '''  Handles the <see cref="DataGridView.RowsAdded"/> event
    '''  for the <see cref="DgvCareLinkUsers"/> DataGridView.
    '''  Enables or disables the delete button cell based on whether
    '''  the row belongs to the logged-on user.
    ''' </summary>
    ''' <param name="sender">
    '''  The source of the event, a <see cref="DataGridView"/> control.
    ''' </param>
    ''' <param name="e">
    '''  A <see cref="DataGridViewRowsAddedEventArgs"/> that contains the event data.
    ''' </param>
    Private Sub DgvCareLinkUsers_RowsAdded(sender As Object, e As DataGridViewRowsAddedEventArgs) _
        Handles DgvCareLinkUsers.RowsAdded

        If s_allUserSettingsData.Count = 0 Then Exit Sub
        Dim dgv As DataGridView = CType(sender, DataGridView)
        For i As Integer = e.RowIndex To e.RowIndex + (e.RowCount - 1)
            Const columnName As String = "DgvCareLinkUsersDeleteRow"
            Dim disableButtonCell As DataGridViewDisableButtonCell =
                CType(dgv.Rows(index:=i).Cells(columnName), DataGridViewDisableButtonCell)

            Dim careLinkUserName As String = LoginHelpers.LoginDialog.LoggedOnUser?.CareLinkUserName
            disableButtonCell.Enabled = s_allUserSettingsData(index:=i).CareLinkUserName <> careLinkUserName
        Next
    End Sub

    ''' <summary>
    '''  Initializes the <see cref="DgvCareLinkUsers"/> DataGridView
    '''  with columns and sets its data source.
    '''  Adds columns for user ID, delete row button, username, password, country code,
    '''  time zone, auto login, partner, and patient user ID.
    ''' </summary>
    ''' <param name="dgv">The <see cref="DataGridView"/> to initialize.</param>
    Private Sub InitializeDgvCareLinkUsers(dgv As DataGridView)
        dgv.RowHeadersVisible = False

        Dim dgvCareLinkUsersID As New DataGridViewTextBoxColumn With {
            .DataPropertyName = "ID",
            .HeaderText = "ID",
            .Name = NameOf(dgvCareLinkUsersID),
            .ReadOnly = True,
            .Width = 43}

        Dim dgvCareLinkUsersDeleteRow As New DataGridViewDisableButtonColumn With {
            .DataPropertyName = "DeleteRow",
            .HeaderText = EmptyString,
            .Name = NameOf(dgvCareLinkUsersDeleteRow),
            .ReadOnly = True,
            .Text = "Delete Row",
            .UseColumnTextForButtonValue = True,
            .Width = 5}

        Dim dgvCareLinkUsersCareLinkUserName As New DataGridViewTextBoxColumn With {
            .AutoSizeMode = AllCells,
            .DataPropertyName = "CareLinkUserName",
            .HeaderText = $"CareLink™ UserName",
            .MinimumWidth = 125,
            .Name = NameOf(dgvCareLinkUsersCareLinkUserName),
            .Width = 125}

        Dim dgvCareLinkUsersCareLinkPassword As New DataGridViewTextBoxColumn With {
            .AutoSizeMode = AllCells,
            .DataPropertyName = "CareLinkPassword",
            .HeaderText = $"CareLink™ Password",
            .Name = NameOf(dgvCareLinkUsersCareLinkPassword),
            .Width = 120}

        Dim dgvCareLinkUsersCountryCode As New DataGridViewTextBoxColumn With {
            .AutoSizeMode = AllCells,
            .DataPropertyName = "CountryCode",
            .HeaderText = "Country Code",
            .Name = NameOf(dgvCareLinkUsersCountryCode),
            .Width = 97}

        Dim dgvCareLinkUsersUseLocalTimeZone As New DataGridViewCheckBoxColumn With {
            .AutoSizeMode = AllCells,
            .DataPropertyName = "UseLocalTimeZone",
            .HeaderText = $"Use Local{vbCrLf}Time Zone",
            .Name = NameOf(dgvCareLinkUsersUseLocalTimeZone),
            .Width = 86}

        Dim dgvCareLinkUsersAutoLogin As New DataGridViewCheckBoxColumn With {
            .AutoSizeMode = AllCells,
            .DataPropertyName = "AutoLogin",
            .HeaderText = "Auto Login",
            .Name = NameOf(dgvCareLinkUsersAutoLogin),
            .Width = 65}

        Dim dgvCareLinkUsersCareLinkPartner As New DataGridViewCheckBoxColumn With {
            .AutoSizeMode = AllCells,
            .DataPropertyName = "CareLinkPartner",
            .HeaderText = $"CareLink™ Partner",
            .Name = NameOf(dgvCareLinkUsersCareLinkPartner),
            .Width = 86}

        Dim dgvCareLinkPatientUserID As New DataGridViewTextBoxColumn With {
            .AutoSizeMode = AllCells,
            .DataPropertyName = "CareLinkPatientUserID",
            .HeaderText = $"CareLink™ Patient UserID",
            .Name = NameOf(dgvCareLinkPatientUserID),
            .Width = 97}

        Dim dataGridViewColumns As DataGridViewColumn() = New DataGridViewColumn() {
            dgvCareLinkUsersID,
            dgvCareLinkUsersDeleteRow,
            dgvCareLinkUsersCareLinkUserName,
            dgvCareLinkUsersCareLinkPassword,
            dgvCareLinkUsersCountryCode,
            dgvCareLinkUsersUseLocalTimeZone,
            dgvCareLinkUsersAutoLogin,
            dgvCareLinkUsersCareLinkPartner,
            dgvCareLinkPatientUserID}
        dgv.Columns.AddRange(dataGridViewColumns)
        dgv.DataSource = Me.CareLinkUserDataRecordBindingSource
        dgv.ApplyForm1GridFonts()
    End Sub

#End Region ' Dgv CareLink™ Users Events

#Region "Dgv Current User Events"

    ''' <summary>
    '''  Handles the <see cref="DataGridView.ColumnAdded"/> event
    '''  for <see cref="DgvCurrentUser"/> DataGridView.
    '''  This event is raised when the data binding operation is complete.
    '''  It clears the selection of all DataGridViews to ensure
    '''  no cells are selected after data binding.
    ''' </summary>
    ''' <param name="sender">
    '''  The source of the event, a <see cref="DataGridView"/> control.
    ''' </param>
    ''' <param name="e">
    '''  A <see cref="DataGridViewColumnEventArgs"/> that contains the event data.
    ''' </param>
    Private Sub DgvCurrentUser_CellFormatting(sender As Object, e As DataGridViewCellFormattingEventArgs) _
        Handles DgvCurrentUser.CellFormatting

        Dim dgv As DataGridView = CType(sender, DataGridView)
        Dim columnName As String = Nothing
        If Not DgvCellFormattingValidate(dgv, e, columnName) Then Return
        Try
            Dim valueType As Type = dgv.Columns(index:=e.ColumnIndex).ValueType
            If e.Value.ToString.Contains(value:=" "c) Then
                dgv.CellFormattingDefault(e)
            Else
                dgv.CellFormattingSingleWord(e)
            End If
        Catch ex As Exception
            Debugger.Break()
        End Try
    End Sub

    Private Sub DgvCurrentUser_ColumnAdded(sender As Object, e As DataGridViewColumnEventArgs) _
        Handles DgvCurrentUser.ColumnAdded

        e.Column.SortMode = NotSortable
        Dim align As DataGridViewContentAlignment = DataGridViewContentAlignment.MiddleLeft
        Dim padding As New Padding(all:=1)
        Dim cellStyle As New DataGridViewCellStyle()
        cellStyle.SetCellStyle(align, padding)
        e.DgvColumnAdded(cellStyle, forceReadOnly:=True, caption:=Nothing)
    End Sub

#End Region ' Dgv Current User Events

#Region "Dgv Insulin Events"

    ''' <summary>
    '''  Handles the <see cref="DataGridView.ColumnAdded"/> event
    '''  for the <see cref="DgvInsulin"/> DataGridView.
    '''  This event is raised when a new column is added to the DataGridView.
    '''  It sets the properties of the newly added column, such as sort mode,
    '''  visibility, and cell style.
    ''' </summary>
    ''' <param name="sender">
    '''  The source of the event, a <see cref="DataGridView"/> control.
    ''' </param>
    ''' <param name="e">
    '''  A <see cref="DataGridViewColumnEventArgs"/> that contains the event data.
    ''' </param>
    Private Sub DgvInsulin_CellFormatting(sender As Object, e As DataGridViewCellFormattingEventArgs) _
        Handles DgvInsulin.CellFormatting

        Dim dgv As DataGridView = CType(sender, DataGridView)
        Dim columnName As String = Nothing
        If Not DgvCellFormattingValidate(dgv, e, columnName) Then Return
        Try
            Select Case columnName
                Case NameOf(Insulin.RecordNumber)
                    e.CellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter
                    dgv.CellFormattingDefault(e)

                Case NameOf(Insulin.DisplayTime),
                     NameOf(Insulin.Timestamp)
                    dgv.CellFormattingDateTime(e)

                Case NameOf(Insulin.DisplayTimeAsString),
                     NameOf(Insulin.TimestampAsString)
                    e.CellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter
                    dgv.CellFormattingDefault(e)

                Case NameOf(Insulin.ActivationType)
                    e.CellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter
                    Select Case Convert.ToString(e.Value)
                        Case "AUTOCORRECTION"
                            e.Value = "Auto Correction"
                            Dim textColor As Color = GetGraphLineColor(key:="Auto Correction")
                            dgv.CellFormattingApplyColor(e, textColor)
                        Case "FAST", "RECOMMENDED", "UNDETERMINED"
                            dgv.CellFormattingToTitle(e)
                        Case Else
                            dgv.CellFormattingDefault(e)
                    End Select

                Case NameOf(Insulin.BolusType),
                     NameOf(Insulin.InsulinType)
                    e.CellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter
                    dgv.CellFormattingToTitle(e)

                Case NameOf(Insulin.SafeMealReduction)
                    If dgv.CellFormattingBasal(e) >= GetMinBasal() Then
                        dgv.CellFormattingApplyColor(e, textColor:=Color.OrangeRed)
                    Else
                        e.Value = EmptyString
                        dgv.CellFormattingDefault(e)
                    End If

                Case NameOf(Insulin.DeliveredExtendedAmount),
                     NameOf(Insulin.DeliveredFastAmount),
                     NameOf(Insulin.ProgrammedExtendedAmount),
                     NameOf(Insulin.ProgrammedFastAmount)
                    dgv.CellFormattingBasal(e)

                Case NameOf(Insulin.ProgrammedDuration),
                     NameOf(Insulin.EffectiveDuration)
                    dgv.CellFormattingInteger(e, message:="")

                Case NameOf(Insulin.Completed)
                    dgv.CellFormattingSingleWord(e)

                Case NameOf(Insulin.Kind),
                     NameOf(Insulin.Type)
                    dgv.CellFormattingDefault(e)

                Case Else
                    dgv.CellFormattingDefault(e)
            End Select
        Catch ex As Exception
            Debugger.Break()
        End Try
    End Sub

    Private Sub DgvInsulin_ColumnAdded(sender As Object, e As DataGridViewColumnEventArgs) _
        Handles DgvInsulin.ColumnAdded

        Dim dgv As DataGridView = CType(sender, DataGridView)
        With e.Column
            e.DgvColumnAdded(
                cellStyle:=GetCellStyle(Of Insulin)(.Name),
                forceReadOnly:=True,
                CType(dgv.DataSource, DataTable).Columns(.Index).Caption)
        End With
    End Sub

    ''' <summary>
    '''  Handles the DataGridView's DataBindingComplete event.
    '''  This event is raised when the data binding operation is complete.
    '''  It clears the selection of all DataGridViews to ensure no cells
    '''  are selected after data binding.
    ''' </summary>
    ''' <param name="sender">The source of the event.</param>
    '''  The source of the event, a <see cref="DataGridView"/> control.
    ''' </param>
    ''' <param name="e">
    '''  The DataGridViewBindingCompleteEventArgs containing the event data.
    ''' </param>
    ''' <remarks>
    '''  This event is used to customize the appearance of DataGridViews
    '''  after data binding is complete.
    ''' </remarks>
    Private Sub DgvInsulin_DataBindingComplete(sender As Object, e As DataGridViewBindingCompleteEventArgs) _
        Handles DgvInsulin.DataBindingComplete

        Dim dgv As DataGridView = CType(sender, DataGridView)
        ' Ensure per-grid hiding is applied immediately after binding
        Dim valuelist As New List(Of String) From {"NaN", "0"}
        dgv.ApplyDisplayNames(Of Insulin)()
        HideDataGridViewColumnsByName(Of Insulin)(dgv)
        HideUnneededColumns(dgv, columnName:=NameOf(Insulin.DeliveredExtendedAmount), valuelist)
        HideUnneededColumns(dgv, columnName:=NameOf(Insulin.ProgrammedExtendedAmount), valuelist)
        HideUnneededColumns(dgv, columnName:=NameOf(Insulin.ProgrammedDuration), valuelist)
        HideUnneededColumns(dgv, columnName:=NameOf(Insulin.EffectiveDuration), valuelist)
        HideUnneededColumns(dgv, columnName:=NameOf(Insulin.InsulinType), valuelist)
        dgv.ClearSelection()
        ' Signal that this binding finished so the form can clear busy cursor when all done.
        Me.BindingFinished(dgv)
    End Sub

#End Region ' Dgv Insulin Events

#Region "Dgv Last Alarm Events"

    Private Sub DgvLastAlarm_CellFormatting(sender As Object, e As DataGridViewCellFormattingEventArgs) _
        Handles DgvLastAlarm.CellFormatting

        DgvNotification_CellFormatting(sender, e)

    End Sub

    ''' <summary>
    '''  Handles the <see cref="DataGridView.ColumnAdded"/> event
    '''  for the <see cref="DgvLastAlarm"/> DataGridView.
    '''  This event is raised when a new column is added to the DataGridView.
    '''  It sets the properties of the newly added column, such as sort mode,
    '''  visibility, and cell style.
    ''' </summary>
    ''' <param name="sender">
    '''  The source of the event, a <see cref="DataGridView"/> control.
    ''' </param>
    ''' <param name="e">
    '''  A <see cref="DataGridViewColumnEventArgs"/> that contains the event data.
    ''' </param>
    Private Sub DgvLastAlarm_ColumnAdded(sender As Object, e As DataGridViewColumnEventArgs) _
        Handles DgvLastAlarm.ColumnAdded

        Dim dgv As DataGridView = CType(sender, DataGridView)
        With e.Column
            .SortMode = NotSortable
            e.DgvColumnAdded(
                cellStyle:=GetCellStyle(Of LastAlarm)(.Name),
                forceReadOnly:=True,
                CType(dgv.DataSource, DataTable).Columns(.Index).Caption)
        End With
    End Sub

    Private Sub DgvLastAlarm_DataBindingComplete(sender As Object, e As DataGridViewBindingCompleteEventArgs) _
        Handles DgvLastAlarm.DataBindingComplete

        Dim dgv As DataGridView = CType(sender, DataGridView)
        ' Ensure per-grid hiding is applied immediately after binding
        HideDataGridViewColumnsByName(Of LastAlarm)(dgv)
        dgv.ApplyDisplayNames(Of LastAlarm)()
        dgv.ClearSelection()
        ' Signal that this binding finished so the form can clear busy cursor when all done.
        Me.BindingFinished(dgv)
    End Sub

#End Region ' Dgv Last Alarm Events

#Region "Dgv Last SG Events"

    ''' <summary>
    '''  Handles the <see cref="DataGridView.CellFormatting"/> event for the <see cref="DgvSGs"/> and
    '''  <see cref="DgvLastSG"/> DataGridView controls.
    '''  This event is raised when a cell in the DataGridView needs to be formatted.
    '''  It applies specific formatting rules based on the column name and userName type.
    ''' </summary>
    ''' <param name="sender">The source of the event.</param>
    ''' <param name="e">
    '''  A <see cref="DataGridViewCellFormattingEventArgs"/> that contains the event data.
    ''' </param>
    Private Sub DgvLastSG_CellFormatting(sender As Object, e As DataGridViewCellFormattingEventArgs) _
        Handles DgvLastSG.CellFormatting

        Dim dgv As DataGridView = CType(sender, DataGridView)
        Dim columnName As String = Nothing
        If Not DgvCellFormattingValidate(dgv, e, columnName) Then Return
        Try
            Select Case columnName
                Case NameOf(SG.Sg),
                     NameOf(SG.SgMgdL),
                     NameOf(SG.SgMmolL)
                    Dim sgValue As Single = Convert.ToSingle(e.Value)
                    If sgValue = 0 Then
                        e.Value = "NaN"
                    End If
                    dgv.CellFormattingSg(e, partialKey:=NameOf(SG.Sg))
                    e.CellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter

                Case NameOf(LastSG.TimestampAsString)
                    dgv.CellFormattingDefault(e)
                    e.CellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter

                Case NameOf(LastSG.SensorState)
                    If Equals(e.Value, "NO_ERROR_MESSAGE") Then
                        dgv.CellFormattingToTitle(e)
                    Else
                        dgv.CellFormattingApplyColor(e, textColor:=Color.Red)
                        dgv.CellFormattingToTitle(e)
                    End If

                Case NameOf(LastSG.Kind),
                     NameOf(LastSG.Version)
                    dgv.CellFormattingDefault(e)

                Case NameOf(LastSG.Filler)
                    ' Ignore filler column for formatting; no action needed.

                Case Else
                    dgv.CellFormattingDefault(e)
            End Select
        Catch ex As Exception
            Debugger.Break()
        End Try
    End Sub

    Private Sub DgvLastSG_ColumnAdded(sender As Object, e As DataGridViewColumnEventArgs) _
        Handles DgvLastSG.ColumnAdded

        With e.Column
            .AutoSizeMode =
                If(e.Column.Name = "SensorState",
                   Fill,
                   AllCells)

            ' Column visibility is handled centrally (HideDataGridViewColumnsByName)
            Dim dgv As DataGridView = CType(sender, DataGridView)
            e.DgvColumnAdded(
                cellStyle:=GetCellStyle(Of LastSG)(.Name),
                forceReadOnly:=True,
                CType(dgv.DataSource, DataTable).Columns(.Index).Caption)
            .SortMode = NotSortable
        End With
    End Sub

    ''' <summary>
    '''  Handles the <see cref="DataGridView.DataBindingComplete"/> event for the
    '''  <see cref="DgvLastSG"/> DataGridView controls.
    '''  This event is raised when the data binding operation is complete.
    '''  It sets the column <see cref="autosize"/> modes and sort glyphs,
    '''  and ensures the last column is filled and wrapped.
    ''' </summary>
    ''' <param name="sender">
    '''  The source of the event, a <see cref="DataGridView"/> control.
    ''' </param>
    ''' <param name="e">A <see cref="DataGridViewBindingCompleteEventArgs"/> that contains the event data.</param>
    Private Sub DgvLastSG_DataBindingComplete(sender As Object, e As DataGridViewBindingCompleteEventArgs) _
        Handles DgvLastSG.DataBindingComplete

        Dim dgv As DataGridView = CType(sender, DataGridView)
        HideDataGridViewColumnsByName(Of LastSG)(dgv)
        ' Hide Record Index
        dgv.ApplyDisplayNames(Of LastSG)()
        dgv.ClearSelection()
        ' Signal that this binding finished so the form can clear busy cursor when all done.
        Me.BindingFinished(dgv)
    End Sub

#End Region ' Dgv Last SG Events

#Region "Dgv Limits Events"

    ''' <summary>
    '''  Handles the <see cref="DataGridView.ColumnAdded"/> event
    '''  for the <see cref="DgvLimits"/> DataGridView.
    '''  This event is raised when a new column is added to the DataGridView.
    '''  It sets the properties of the newly added column,
    '''  such as sort mode, visibility, and cell style.
    ''' </summary>
    ''' <param name="sender">
    '''  The source of the event, a <see cref="DataGridView"/> control.
    ''' </param>
    ''' <param name="e">
    '''  A <see cref="DataGridViewColumnEventArgs"/> that contains the event data.
    ''' </param>
    Private Sub DgvLimits_CellFormatting(sender As Object, e As DataGridViewCellFormattingEventArgs) _
        Handles DgvLimits.CellFormatting

        Dim dgv As DataGridView = CType(sender, DataGridView)
        Dim columnName As String = Nothing
        If Not DgvCellFormattingValidate(dgv, e, columnName) Then Return
        Try
            Select Case columnName
                Case NameOf(Limit.HighLimit),
                     NameOf(Limit.NightHighLimit)
                    dgv.CellFormattingSg(e, partialKey:=columnName)

                Case NameOf(Limit.LowLimit),
                     NameOf(Limit.NightLowLimit)
                    dgv.CellFormattingSg(e, partialKey:=columnName)

                Case NameOf(Limit.Timestamp)
                    dgv.CellFormattingDateTime(e)

                Case NameOf(Limit.TimestampAsString)
                    e.CellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter
                    dgv.CellFormattingDefault(e)

                Case NameOf(Limit.Index)
                    dgv.CellFormattingDefault(e)

                Case NameOf(Limit.Kind),
                     NameOf(Limit.Version)
                    dgv.CellFormattingDefault(e)

                Case NameOf(Limit.isHighDayNightEnabled),
                     NameOf(Limit.isLowDayNightEnabled)
                    dgv.CellFormattingSingleWord(e)

                Case NameOf(Limit.LowDayStartsAt),
                     NameOf(Limit.HighDayStartsAt),
                     NameOf(Limit.LowNightStartsAt),
                     NameOf(Limit.HighNightStartsAt)
                    e.CellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter
                    dgv.CellFormattingMinutesToTime(e, minutes:=CInt(e.Value))

                Case NameOf(Limit.Filler)
                    ' Ignore filler column for formatting; no action needed.

                Case Else
                    dgv.CellFormattingDefault(e)
            End Select
        Catch ex As Exception
            Debugger.Break()
        End Try
    End Sub

    Private Sub DgvLimits_ColumnAdded(sender As Object, e As DataGridViewColumnEventArgs) _
        Handles DgvLimits.ColumnAdded

        Dim dgv As DataGridView = CType(sender, DataGridView)
        With e.Column
            .SortMode = NotSortable
            ' Column visibility is handled centrally (HideDataGridViewColumnsByName)
            e.DgvColumnAdded(
                cellStyle:=GetCellStyle(Of Limit)(.Name),
                forceReadOnly:=True,
                CType(dgv.DataSource, DataTable).Columns(.Index).Caption)
        End With
    End Sub

    Private Sub DgvLimits_DataBindingComplete(sender As Object, e As DataGridViewBindingCompleteEventArgs) _
        Handles DgvLimits.DataBindingComplete

        Dim dgv As DataGridView = CType(sender, DataGridView)
        ' Ensure per-grid hiding is applied immediately after binding
        HideDataGridViewColumnsByName(Of Limit)(dgv)
        dgv.ApplyDisplayNames(Of Limit)()
        dgv.ClearSelection()
        ' Signal that this binding finished so the form can clear busy cursor when all done.
        Me.BindingFinished(dgv)
    End Sub

#End Region ' Dgv Limits Events

#Region "Dgv Low Glucose Suspended Events"

    ''' <summary>
    '''  Handles the <see cref="DataGridView.ColumnAdded"/> event for
    '''  the <see cref="DgvLowGlucoseSuspended"/> DataGridView.
    '''  This event is raised when a new column is added to the DataGridView.
    '''  It sets the properties of the newly added column, such as sort mode,
    '''  visibility, and cell style.
    ''' </summary>
    ''' <param name="sender">
    '''  The source of the event, a <see cref="DataGridView"/> control.
    ''' </param>
    ''' <param name="e">
    '''  A <see cref="DataGridViewColumnEventArgs"/> that contains the event data.
    ''' </param>
    Private Sub DgvLowGlucoseSuspended_CellFormatting(sender As Object, e As DataGridViewCellFormattingEventArgs) _
        Handles DgvLowGlucoseSuspended.CellFormatting

        Dim dgv As DataGridView = CType(sender, DataGridView)
        Dim columnName As String = Nothing
        If Not DgvCellFormattingValidate(dgv, e, columnName) Then Return
        Try
            Select Case columnName
                Case NameOf(LowGlucoseSuspended.RecordNumber)
                    e.CellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter
                    dgv.CellFormattingDefault(e)

                Case NameOf(LowGlucoseSuspended.DisplayTime),
                     NameOf(LowGlucoseSuspended.Timestamp)
                    dgv.CellFormattingDateTime(e)

                Case NameOf(LowGlucoseSuspended.DisplayTimeAsString),
                     NameOf(LowGlucoseSuspended.TimestampAsString)
                    e.CellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter
                    dgv.CellFormattingDefault(e)

                Case NameOf(LowGlucoseSuspended.DeliverySuspended)
                    dgv.CellFormattingSingleWord(e)

                Case NameOf(LowGlucoseSuspended.Kind),
                     NameOf(LowGlucoseSuspended.Type)
                    dgv.CellFormattingDefault(e)

                Case NameOf(LowGlucoseSuspended.Filler)
                    ' Ignore filler column for formatting; no action needed.

                Case Else
                    dgv.CellFormattingDefault(e)
            End Select
        Catch ex As Exception
            Debugger.Break()
        End Try
    End Sub

    Private Sub DgvLowGlucoseSuspended_ColumnAdded(sender As Object, e As DataGridViewColumnEventArgs) _
        Handles DgvLowGlucoseSuspended.ColumnAdded

        Dim dgv As DataGridView = CType(sender, DataGridView)
        With e.Column
            .SortMode = NotSortable
            ' Column visibility is handled centrally (HideDataGridViewColumnsByName)
            e.DgvColumnAdded(
                cellStyle:=GetCellStyle(Of LowGlucoseSuspended)(.Name),
                forceReadOnly:=True,
                CType(dgv.DataSource, DataTable).Columns(.Index).Caption)
        End With
    End Sub

    ''' <summary>
    '''  Handles the <see cref="DataGridView.DataBindingComplete"/>
    '''  event for the <see cref="DgvLowGlucoseSuspended"/> DataGridView.
    ''' </summary>
    ''' <param name="sender">
    '''  The source of the event, a <see cref="DataGridView"/> control.
    ''' </param>
    ''' <param name="e">
    '''  A <see cref="DataGridViewBindingCompleteEventArgs"/> that contains the event data.
    ''' </param>
    Private Sub DgvLowGlucoseSuspended_DataBindingComplete(sender As Object,
                                                           e As DataGridViewBindingCompleteEventArgs) _
        Handles DgvLowGlucoseSuspended.DataBindingComplete

        Dim dgv As DataGridView = CType(sender, DataGridView)
        ' Ensure per-grid hiding is applied immediately after binding
        HideDataGridViewColumnsByName(Of LowGlucoseSuspended)(dgv)
        dgv.ApplyDisplayNames(Of LowGlucoseSuspended)()
        dgv.ClearSelection()
        ' Signal that this binding finished so the form can clear busy cursor when all done.
        Me.BindingFinished(dgv)
    End Sub

#End Region ' Dgv Low Glucose Suspended Events

#Region "Dgv Meal Events"

    ''' <summary>
    '''  Handles the <see cref="DataGridView.ColumnAdded"/> event
    '''  for the <see cref="DgvMeal"/> DataGridView.
    '''  This event is raised when a new column is added to the DataGridView.
    '''  It sets the properties of the newly added column,
    '''  such as sort mode, visibility, and cell style.
    ''' </summary>
    ''' <param name="sender">
    '''  The source of the event, a <see cref="DataGridView"/> control.
    ''' </param>
    ''' <param name="e">
    '''  A <see cref="DataGridViewColumnEventArgs"/> that contains the event data.
    ''' </param>
    Private Sub DgvMeal_CellFormatting(sender As Object, e As DataGridViewCellFormattingEventArgs) _
        Handles DgvMeal.CellFormatting

        Dim dgv As DataGridView = CType(sender, DataGridView)
        Dim columnName As String = Nothing
        If Not DgvCellFormattingValidate(dgv, e, columnName) Then Return
        Try
            Select Case columnName
                Case NameOf(Meal.RecordNumber)
                    e.CellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter
                    dgv.CellFormattingDefault(e)

                Case NameOf(Meal.DisplayTime),
                     NameOf(Meal.Timestamp)
                    dgv.CellFormattingDateTime(e)

                Case NameOf(Meal.DisplayTimeAsString),
                     NameOf(Meal.TimestampAsString)
                    e.CellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter
                    dgv.CellFormattingDefault(e)

                Case NameOf(Meal.Amount)
                    dgv.CellFormattingInteger(e, message:="Grams")

                Case NameOf(Meal.Kind),
                     NameOf(Meal.Type)
                    dgv.CellFormattingDefault(e)

                Case NameOf(Meal.Filler)
                    ' Ignore filler column for formatting; no action needed.

                Case Else
                    dgv.CellFormattingDefault(e)
            End Select
        Catch ex As Exception
            Debugger.Break()
        End Try
    End Sub

    Private Sub DgvMeal_ColumnAdded(sender As Object, e As DataGridViewColumnEventArgs) _
        Handles DgvMeal.ColumnAdded

        Dim dgv As DataGridView = CType(sender, DataGridView)
        With e.Column
            .SortMode = NotSortable
            ' Column visibility is handled centrally (HideDataGridViewColumnsByName)
            e.DgvColumnAdded(
                cellStyle:=GetCellStyle(Of Meal)(.Name),
                forceReadOnly:=True,
                CType(dgv.DataSource, DataTable).Columns(.Index).Caption)
        End With
    End Sub

    Private Sub DgvMeal_DataBindingComplete(sender As Object, e As DataGridViewBindingCompleteEventArgs) _
        Handles DgvMeal.DataBindingComplete

        Dim dgv As DataGridView = CType(sender, DataGridView)
        HideDataGridViewColumnsByName(Of Meal)(dgv)
        dgv.ApplyDisplayNames(Of Meal)()
        dgv.ClearSelection()
        ' Signal that this binding finished so the form can clear busy cursor when all done.
        Me.BindingFinished(dgv)
    End Sub

#End Region ' Dgv Meal Events

#Region "Dgv Pump Banner State Events"

    ''' <summary>
    '''  Handles the <see cref="DataGridView.ColumnAdded"/> event for
    '''  the <see cref="DgvPumpBannerState"/> DataGridView.
    '''  This event is raised when a new column is added to the DataGridView.
    '''  It sets the properties of the newly added column, such as
    '''  sort mode, visibility, and cell style.
    ''' </summary>
    ''' <param name="sender">
    '''  The source of the event, a <see cref="DataGridView"/> control.
    ''' </param>
    ''' <param name="e">
    '''  A <see cref="DataGridViewColumnEventArgs"/> that contains the event data.
    ''' </param>
    Private Sub DgvPumpBannerState_CellFormatting(sender As Object, e As DataGridViewCellFormattingEventArgs) _
        Handles DgvPumpBannerState.CellFormatting

        Dim dgv As DataGridView = CType(sender, DataGridView)
        If e.ColumnIndex < 0 OrElse e.ColumnIndex >= dgv.Columns.Count Then Return
        Dim columnName As String = dgv.Columns(index:=e.ColumnIndex).Name
        If Not dgv.Columns.Contains(columnName) Then Return
        Try
            Select Case columnName
                Case NameOf(BannerState.RecordNumber)
                    ' ignore

                Case NameOf(BannerState.Type)
                    dgv.CellFormattingToTitle(e)

                Case NameOf(BannerState.Message)
                    dgv.CellFormattingToTitle(e)

                Case NameOf(BannerState.TimeRemaining)
                    e.CellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter
                    dgv.CellFormattingDefault(e)

                Case Else
                    dgv.CellFormattingDefault(e)
            End Select
        Catch ex As Exception
            Debugger.Break()
        End Try
    End Sub

    Private Sub DgvPumpBannerState_ColumnAdded(sender As Object, e As DataGridViewColumnEventArgs) _
        Handles DgvPumpBannerState.ColumnAdded

        Dim dgv As DataGridView = CType(sender, DataGridView)
        With e.Column
            .SortMode = NotSortable
            ' Column visibility is handled centrally (HideDataGridViewColumnsByName)
            e.DgvColumnAdded(
                cellStyle:=GetCellStyle(Of BannerState)(.Name),
                forceReadOnly:=True,
                CType(dgv.DataSource, DataTable).Columns(.Index).Caption)
        End With
    End Sub

    Private Sub DgvPumpBannerState_DataBindingComplete(sender As Object, e As DataGridViewBindingCompleteEventArgs) _
        Handles DgvPumpBannerState.DataBindingComplete

        Dim dgv As DataGridView = CType(sender, DataGridView)
        dgv.ApplyDisplayNames(Of BannerState)()

        Dim last As Integer = dgv.Columns.Count - 1
        For index As Integer = 0 To last
            dgv.Columns(index).AutoSizeMode =
                If(index = last,
                   Fill,
                   AllCells)
        Next
        dgv.ClearSelection()
    End Sub

#End Region ' Dgv Banner State Events

#Region "Dgv SGs Events"

    ''' <summary>
    '''  Handles the <see cref="DataGridView.CellFormatting"/> event for the <see cref="DgvSGs"/> and
    '''  <see cref="DgvSgs"/> DataGridView controls.
    '''  This event is raised when a cell in the DataGridView needs to be formatted.
    '''  It applies specific formatting rules based on the column name and userName type.
    ''' </summary>
    ''' <param name="sender">The source of the event.</param>
    ''' <param name="e">
    '''  A <see cref="DataGridViewCellFormattingEventArgs"/> that contains the event data.
    ''' </param>
    Private Sub DgvSGs_CellFormatting(sender As Object, e As DataGridViewCellFormattingEventArgs) _
        Handles DgvSGs.CellFormatting

        Dim dgv As DataGridView = CType(sender, DataGridView)
        Dim columnName As String = Nothing
        If Not DgvCellFormattingValidate(dgv, e, columnName) Then Return
        Try
            Select Case columnName
                Case NameOf(SG.RecordNumber)
                    e.CellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter
                    dgv.CellFormattingDefault(e)

                Case NameOf(SG.TimestampAsString)
                    e.CellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter
                    dgv.CellFormattingDefault(e)

                Case NameOf(SG.Timestamp)
                    e.CellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter
                    dgv.CellFormattingDateTime(e)

                Case NameOf(SG.SensorState)
                    e.CellStyle.WrapMode = DataGridViewTriState.False
                    e.CellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter
                    If Equals(e.Value, "NO_ERROR_MESSAGE") Then
                        dgv.CellFormattingDefault(e)
                    Else
                        dgv.CellFormattingApplyColor(e, textColor:=Color.Red)
                        dgv.CellFormattingDefault(e)
                    End If

                Case NameOf(SG.Sg),
                     NameOf(SG.SgMgdL),
                     NameOf(SG.SgMmolL)
                    Dim sgValue As Single = Convert.ToSingle(e.Value)
                    If sgValue = 0 Then
                        e.Value = "NaN"
                    End If
                    dgv.CellFormattingSg(e, partialKey:=NameOf(SG.Sg))
                    e.CellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter
                Case NameOf(SG.TimeChange)
                    e.CellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter
                    dgv.CellFormattingToTitle(e)

                Case NameOf(SG.Message)
                    e.Value = Convert.ToString(e.Value).Replace(oldValue:=vbCrLf, newValue:=" ")
                    dgv.CellFormattingDefault(e)

                Case NameOf(SG.IsBackfill)
                    e.CellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter
                    dgv.CellFormattingToTitle(e)

                Case NameOf(SG.Kind),
                     NameOf(SG.Version)
                    dgv.CellFormattingDefault(e)

                Case Else
                    dgv.CellFormattingDefault(e)
            End Select
        Catch ex As Exception
            Debugger.Break()
        End Try
    End Sub

    Private Sub DgvSGs_CellPainting(sender As Object, e As DataGridViewCellPaintingEventArgs) _
        Handles DgvSGs.CellPainting

        If e.RowIndex <> -1 OrElse e.ColumnIndex < 0 Then Return
        Dim dgv As DataGridView = DirectCast(sender, DataGridView)
        Dim column As DataGridViewColumn = dgv.Columns(e.ColumnIndex)
        Dim direction As SortOrder = column.HeaderCell.SortGlyphDirection
        If dgv.EnableHeadersVisualStyles OrElse e.CellStyle.BackColor.GetBrightness() >= 0.5F OrElse
           direction = SortOrder.None Then Return

        ' WinForms paints a dark native glyph on the dark unthemed header.
        Dim paintParts As DataGridViewPaintParts =
            e.PaintParts And Not DataGridViewPaintParts.ContentBackground
        e.Paint(e.ClipBounds, paintParts)
        Dim scale As Double = dgv.DeviceDpi / 96.0
        Dim width As Integer = CInt(Math.Ceiling(a:=9.0 * scale))
        Dim height As Integer = CInt(Math.Ceiling(a:=7.0 * scale))
        Dim margin As Integer = CInt(Math.Ceiling(a:=5.0 * scale))
        Dim x As Integer =
            If(dgv.RightToLeft = RightToLeft.Yes,
               e.CellBounds.Left + e.CellStyle.Padding.Left + margin,
               e.CellBounds.Right - e.CellStyle.Padding.Right - margin - width)
        Dim y As Integer = e.CellBounds.Top + ((e.CellBounds.Height - height) \ 2)
        Dim points As Point() =
                If(direction = SortOrder.Ascending,
                   {New Point(x, y:=y + height - 1),
                    New Point(x:=x + width - 1, y:=y + height - 1),
                    New Point(x:=x + (width \ 2), y)},
                   {New Point(x, y), New Point(x:=x + width - 1, y),
                    New Point(x:=x + (width \ 2), y:=y + height - 1)})
        Dim gState As Drawing2D.GraphicsState = e.Graphics.Save()
        Try
            e.Graphics.SetClip(rect:=e.ClipBounds, combineMode:=Drawing2D.CombineMode.Intersect)
            Dim foreground As Color =
                If((e.State And DataGridViewElementStates.Selected) <> 0,
                    e.CellStyle.SelectionForeColor,
                    e.CellStyle.ForeColor)
            Using brush As New SolidBrush(color:=foreground)
                e.Graphics.FillPolygon(brush, points)
            End Using
        Finally
            e.Graphics.Restore(gState)
        End Try
        e.Handled = True
    End Sub

    ''' <summary>
    '''  Handles the <see cref="DataGridView.ColumnAdded"/> event for the <see cref="DgvSGs"/> DataGridView control.
    '''  This event is raised when a new column is added to the DataGridView.
    '''  It sets the properties of the newly added column, such as auto size mode,
    '''  visibility, cell style, and sort mode.
    ''' </summary>
    ''' <param name="sender">
    '''  The source of the event, a <see cref="DataGridView"/> control.
    ''' </param>
    ''' <param name="e">
    '''  A <see cref="DataGridViewColumnEventArgs"/> that contains the event data.
    ''' </param>
    Private Sub DgvSgs_ColumnAdded(sender As Object, e As DataGridViewColumnEventArgs) _
        Handles DgvSGs.ColumnAdded

        ' Column visibility is handled centrally (HideDataGridViewColumnsByName)
        Dim dgv As DataGridView = CType(sender, DataGridView)
        e.DgvColumnAdded(
                cellStyle:=GetCellStyle(Of SG)(e.Column.Name),
                forceReadOnly:=True,
                CType(dgv.DataSource, DataTable).Columns(e.Column.Index).Caption)
        Select Case e.Column.Index
            Case 0
                e.Column.SortMode = Programmatic
                e.Column.HeaderCell.SortGlyphDirection = SortOrder.Descending
            Case 1
                e.Column.SortMode = Automatic
                e.Column.HeaderCell.SortGlyphDirection = SortOrder.None
            Case Else
                e.Column.SortMode = NotSortable
        End Select
    End Sub

    ''' <summary>
    '''  Handles the <see cref="DataGridView.ColumnHeaderMouseClick"/> event for the
    '''  <see cref="DgvSGs"/> DataGridView control.
    '''  This event is raised when a column header
    '''  is clicked, and sorts the DataGridView by the clicked column.
    '''  Only sorts when the first column header is clicked.
    ''' </summary>
    ''' <param name="sender">
    '''  The source of the event, a <see cref="DataGridView"/> control.
    ''' </param>
    ''' <param name="e">
    '''  A <see cref="DataGridViewCellMouseEventArgs"/> that contains the event data.
    ''' </param>
    Private Sub DgvSGs_ColumnHeaderMouseClick(sender As Object, e As DataGridViewCellMouseEventArgs) _
        Handles DgvSGs.ColumnHeaderMouseClick

        If e.ColumnIndex <> 0 Then Exit Sub
        Dim dgv As DataGridView = CType(sender, DataGridView)
        Dim dataGridViewColumn As DataGridViewColumn = dgv.Columns(index:=e.ColumnIndex)
        Dim direction As ListSortDirection = ListSortDirection.Ascending

        Select Case dataGridViewColumn.HeaderCell.SortGlyphDirection
            Case SortOrder.None, SortOrder.Ascending
                direction = ListSortDirection.Descending
            Case SortOrder.Descending
                direction = ListSortDirection.Ascending
        End Select

        dgv.Sort(dataGridViewColumn, direction)
    End Sub

    ''' <summary>
    '''  Handles the <see cref="DataGridView.DataBindingComplete"/> event for the
    '''  <see cref="DgvSGs"/> DataGridView control.
    '''  Updates the sort glyph and clears the selection after binding or sorting.
    ''' </summary>
    ''' <param name="sender">
    '''  The source of the event, a <see cref="DataGridView"/> control.
    ''' </param>
    ''' <param name="e">A <see cref="DataGridViewBindingCompleteEventArgs"/> that contains the event data.</param>
    Private Sub DgvSGs_DataBindingComplete(sender As Object, e As DataGridViewBindingCompleteEventArgs) _
        Handles DgvSGs.DataBindingComplete

        Dim dgv As DataGridView = CType(sender, DataGridView)
        Try
            If dgv.Columns.Count > 0 Then
                dgv.Columns(index:=0).HeaderCell.SortGlyphDirection =
                    If(dgv.RowCount > 0,
                       If(EqualsNoCase(a:=dgv.Rows(index:=0).Cells(index:=0).Value.ToString(), b:="1"),
                          SortOrder.Ascending,
                          SortOrder.Descending),
                       SortOrder.None)
                dgv.ClearSelection()
            End If
        Finally
            ' Ensure the binding refcount is decremented even if the formatting
            ' or layout code throws. Swallow any exceptions from BindingFinished
            ' to avoid destabilizing the UI thread.
            Try
                Me.BindingFinished(dgv)
            Catch
            End Try
        End Try
    End Sub

#End Region ' Dgv SGs Events

#Region "Dgv Summary Events"

    ''' <summary>
    '''  Handles the <see cref="DataGridView.CellFormatting"/> event
    '''  for the <see cref="DgvSummary"/> DataGridView.
    '''  This event is raised when a cell's headerText needs to be formatted for display.
    ''' </summary>
    ''' <param name="sender">
    '''  The source of the event, a <see cref="DataGridView"/> control.
    ''' </param>
    ''' <param name="e">
    '''  A <see cref="DataGridViewCellFormattingEventArgs"/> that contains the event data.
    ''' </param>
    Private Sub DgvSummary_CellFormatting(sender As Object, e As DataGridViewCellFormattingEventArgs) _
        Handles DgvSummary.CellFormatting

        Dim dgv As DataGridView = CType(sender, DataGridView)
        Dim key As String = dgv.Rows(index:=e.RowIndex).Cells(columnName:="key").Value.ToString
        Dim eValue As String = Convert.ToString(e.Value)

        Select Case e.ColumnIndex
            Case 0
                e.CellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft
                Dim singleValue As Single = eValue.ParseSingleInvariant()
                If singleValue.IsEqual(integerValue:=CInt(e.Value)) Then
                    dgv.CellFormattingSingleValue(e, digits:=0)
                Else
                    dgv.CellFormattingSingleValue(e, digits:=1)
                End If

            Case 1
                Dim input As String = e.Value.ToString()
                e.Value = NormalizeColonSpacingPreservingTimes(input)
            Case 2
                If e.Value IsNot Nothing Then
                    Dim value As String = e.Value.ToString

                    If value.Contains(value:="_"c) Then
                        e.Value = value.ToTitle
                        e.FormattingApplied = True
                    End If
                    Dim align As DataGridViewContentAlignment
                    Select Case GetItemIndex(key)
                        ' Not Clickable Cells - Left
                        Case ServerDataEnum.conduitSerialNumber,
                             ServerDataEnum.lastConduitDateTime,
                             ServerDataEnum.systemStatusMessage,
                             ServerDataEnum.sensorState,
                             ServerDataEnum.timeFormat,
                             ServerDataEnum.bgUnits,
                             ServerDataEnum.lastSGTrend,
                             ServerDataEnum.sensorLifeText,
                             ServerDataEnum.sensorLifeIcon,
                             ServerDataEnum.infusionStatus,
                             ServerDataEnum.reservoirStatus,
                             ServerDataEnum.infusionRemainingDuration,
                             ServerDataEnum.reservoirIconSelection,
                             ServerDataEnum.infusionStatusIconSelection,
                             ServerDataEnum.pumpBatteryLevelTime,
                             ServerDataEnum.pumpBatteryIconSelection
                            align = DataGridViewContentAlignment.MiddleLeft
                            e.CellStyle.SetCellStyle(align, pad:=New Padding(all:=1))

                        ' Not Clickable Cells - Center
                        Case ServerDataEnum.clientTimeZoneName,
                             ServerDataEnum.lastName,
                             ServerDataEnum.firstName,
                             ServerDataEnum.appModelType,
                             ServerDataEnum.conduitBatteryStatus,
                             ServerDataEnum.medicalDeviceFamily,
                             ServerDataEnum.medicalDeviceInformation,
                             ServerDataEnum.cgmInfo,
                             ServerDataEnum.approvedForTreatment,
                             ServerDataEnum.calibStatus,
                             ServerDataEnum.calFreeSensor,
                             ServerDataEnum.calibrationIconId,
                             ServerDataEnum.finalCalibration,
                             ServerDataEnum.pumpSuspended,
                             ServerDataEnum.conduitInRange,
                             ServerDataEnum.conduitMedicalDeviceInRange,
                             ServerDataEnum.conduitSensorInRange,
                             ServerDataEnum.gstCommunicationState,
                             ServerDataEnum.pumpCommunicationState,
                             ServerDataEnum.isPumpCharging

                            align = DataGridViewContentAlignment.MiddleCenter
                            e.CellStyle.SetCellStyle(align, pad:=New Padding(all:=1))
                        ' Not Clickable - Data Dependent
                        Case ServerDataEnum.appModelNumber,
                             ServerDataEnum.transmitterPairedTime
                            align =
                                If(eValue.IsNumericInAnyCulture,
                                   DataGridViewContentAlignment.MiddleRight,
                                   DataGridViewContentAlignment.MiddleCenter)
                            e.CellStyle.SetCellStyle(align, pad:=New Padding(all:=1))

                        ' Not Clickable Cells - Right
                        Case ServerDataEnum.currentServerTime,
                             ServerDataEnum.conduitBatteryLevel,
                             ServerDataEnum.lastConduitUpdateServerDateTime,
                             ServerDataEnum.maxAutoBasalRate,
                             ServerDataEnum.medicalDeviceTime,
                             ServerDataEnum.lastMedicalDeviceDataUpdateServerTime,
                             ServerDataEnum.timeToNextCalibrationMinutes,
                             ServerDataEnum.timeToNextCalibrationRecommendedMinutes,
                             ServerDataEnum.timeToNextCalibHours,
                             ServerDataEnum.sensorDurationHours,
                             ServerDataEnum.systemStatusTimeRemaining,
                             ServerDataEnum.gstBatteryLevel,
                             ServerDataEnum.reservoirLevelPercent,
                             ServerDataEnum.reservoirAmount,
                             ServerDataEnum.pumpBatteryLevelPercent,
                             ServerDataEnum.reservoirRemainingUnits,
                             ServerDataEnum.maxBolusAmount,
                             ServerDataEnum.sgBelowLimit,
                             ServerDataEnum.lastSensorTime,
                             ServerDataEnum.averageSGFloat,
                             ServerDataEnum.averageSG,
                             ServerDataEnum.belowHypoLimit,
                             ServerDataEnum.aboveHyperLimit,
                             ServerDataEnum.timeInRange

                            align = DataGridViewContentAlignment.MiddleRight
                            e.CellStyle.SetCellStyle(align, pad:=New Padding(all:=1))

                         ' Not Clickable Cells - Integer with comma, align Right
                        Case ServerDataEnum.timeToNextEarlyCalibrationMinutes,
                             ServerDataEnum.sensorDurationMinutes
                            e.Value = $"{CInt(e.Value):N0}"
                            align = DataGridViewContentAlignment.MiddleRight
                            e.CellStyle.SetCellStyle(align, pad:=New Padding(left:=0, top:=1, right:=1, bottom:=1))

                            ' Clickable Cells - Center
                        Case ServerDataEnum.pumpBannerState,
                             ServerDataEnum.therapyAlgorithmState,
                             ServerDataEnum.lastAlarm,
                             ServerDataEnum.activeInsulin,
                             ServerDataEnum.basal,
                             ServerDataEnum.lastSG,
                             ServerDataEnum.limits,
                             ServerDataEnum.markers,
                             ServerDataEnum.sgs,
                             ServerDataEnum.notificationHistory
                            e.CellStyle.SetCellStyle(
                                align:=DataGridViewContentAlignment.MiddleCenter,
                                pad:=New Padding(all:=1))

                        Case Else
                            dgv.CellFormattingDefault(e)
                    End Select
                End If
            Case Else
                dgv.CellFormattingDefault(e)
        End Select
    End Sub

    ''' <summary>
    '''  Handles the <see cref="DataGridView.CellMouseClick"/> event for the
    '''  <see cref="DgvSummary"/> DataGridView.
    '''  When a cell is clicked, checks if the headerText starts with <c>ClickToShowDetails</c>.
    '''  If so, navigates to the appropriate tab or page in the UI based
    '''  on the key in the clicked row.
    '''  This allows users to quickly jump to detailed views for items such as
    '''  last sensor glucose, alarms, insulin, sensor glucose values, limits, markers,
    '''  notification history, therapy algorithm state, pump banner state, or basal.
    ''' </summary>
    ''' <param name="sender">
    '''  The source of the event, typically the <see cref="DgvSummary"/> control.
    ''' </param>
    ''' <param name="e">
    '''  A <see cref="DataGridViewCellMouseEventArgs"/> that contains the event data,
    '''  including the row and column indices.
    ''' </param>
    Private Sub DgvSummary_CellMouseClick(sender As Object, e As DataGridViewCellMouseEventArgs) _
        Handles DgvSummary.CellMouseClick

        If e.RowIndex < 0 OrElse _updating Then Exit Sub
        Dim dgv As DataGridView = CType(sender, DataGridView)
        Dim value As String = dgv.Rows(index:=e.RowIndex).Cells(index:=e.ColumnIndex).Value.ToString
        If value.StartsWithNoCase(value:=ClickToShowDetails) Then
            With Me.TabControlPage1
                Dim key As String = dgv.Rows(index:=e.RowIndex).Cells(columnName:="key").Value.ToString
                Select Case key.GetItemIndex()
                    Case ServerDataEnum.activeInsulin
                        .SelectedIndex = GetTabIndexFromName(tabPageName:=NameOf(TabPage05ActiveInsulin))
                    Case ServerDataEnum.basal
                        .SelectedIndex = GetTabIndexFromName(tabPageName:=NameOf(TabPage06Basal))
                    Case ServerDataEnum.lastAlarm
                        .SelectedIndex = GetTabIndexFromName(tabPageName:=NameOf(TabPage07LastAlarm))
                    Case ServerDataEnum.lastSG
                        .SelectedIndex = GetTabIndexFromName(tabPageName:=NameOf(TabPage08LastSG))
                    Case ServerDataEnum.limits
                        .SelectedIndex = GetTabIndexFromName(tabPageName:=NameOf(TabPage09Limits))
                    Case ServerDataEnum.notificationHistory
                        .SelectedIndex =
                            If(key = "activeNotification",
                               GetTabIndexFromName(tabPageName:=NameOf(TabPage10NotificationActive)),
                               GetTabIndexFromName(tabPageName:=NameOf(TabPage11NotificationsCleared)))

                    Case ServerDataEnum.pumpBannerState
                        .SelectedIndex = GetTabIndexFromName(tabPageName:=NameOf(TabPage12PumpBannerState))
                    Case ServerDataEnum.sgs
                        .SelectedIndex = GetTabIndexFromName(tabPageName:=NameOf(TabPage13SensorGlucose))
                    Case ServerDataEnum.therapyAlgorithmState
                        .SelectedIndex = GetTabIndexFromName(tabPageName:=NameOf(TabPage14TherapyAlgorithmState))
                    Case ServerDataEnum.markers
                        Dim page As Integer = _lastMarkerTabLocation.Page
                        Dim tab As Integer = _lastMarkerTabLocation.Tab
                        If page = 0 Then
                            _lastMarkerTabLocation = New TabLocation(page:=1, tab:=0)
                        End If
                        Me.TabControlPage2.SelectedIndex = _lastMarkerTabLocation.Tab
                        .Visible = False
                End Select
            End With
        End If
    End Sub

    ''' <summary>
    '''  Handles the <see cref="DataGridView.ColumnAdded"/> event
    '''  for the <see cref="DgvSummary"/> DataGridView.
    '''  This event is raised when a new column is added to the DataGridView.
    '''  It sets the properties of the newly added column, such as
    '''  sort mode, visibility, and cell style.
    ''' </summary>
    ''' <param name="sender">
    '''  The source of the event, a <see cref="DataGridView"/> control.
    ''' </param>
    ''' <param name="e">
    '''  A <see cref="DataGridViewColumnEventArgs"/> that contains the event data.
    ''' </param>
    Private Sub DgvSummary_ColumnAdded(sender As Object, e As DataGridViewColumnEventArgs) _
        Handles DgvSummary.ColumnAdded

        Dim dgv As DataGridView = CType(sender, DataGridView)
        With e.Column
            .SortMode = NotSortable
            e.DgvColumnAdded(
                cellStyle:=GetCellStyle(Of SummaryRecord)(.Name),
                forceReadOnly:=True,
                CType(dgv.DataSource, DataTable).Columns(.Index).Caption)
        End With
    End Sub

    ''' <summary>
    '''  Handles the <see cref="DataGridView.SelectionChanged"/> event
    '''  for the <see cref="DgvSummary"/> DataGridView.
    '''  This event is raised when the selection in the DataGridView changes.
    '''  It updates the previous row and column indices to track the last selected cell.
    ''' </summary>
    ''' <param name="sender">
    '''  The source of the event, a <see cref="DataGridView"/> control.
    ''' </param>
    ''' <param name="e">A <see cref="EventArgs"/> that contains the event data.</param>
    Private Sub DgvSummary_SelectionChanged(sender As Object, e As EventArgs) _
        Handles DgvSummary.SelectionChanged

        Dim dgv As DataGridView = DirectCast(sender, DataGridView)
        If dgv.CurrentCell IsNot Nothing AndAlso
            dgv.CurrentCell.RowIndex >= 0 AndAlso
            dgv.CurrentCell.ColumnIndex > 0 Then
            _dgvSummaryPrevRowIndex = dgv.CurrentCell.RowIndex
            _dgvSummaryPrevColIndex = dgv.CurrentCell.ColumnIndex
        End If
    End Sub

#End Region ' Dgv Summary Events

#Region "Dgv Therapy Algorithm State Events"

    ''' <summary>
    '''  Handles the <see cref="DataGridView.CellFormatting"/> event for
    '''  the <see cref="DgvTherapyAlgorithmState"/> DataGridView.
    '''  This event is raised when a cell's headerText needs to be formatted for display.
    ''' </summary>
    ''' <param name="sender">
    '''  The source of the event, a <see cref="DataGridView"/> control.
    ''' </param>
    ''' <param name="e">
    '''  A <see cref="DataGridViewCellFormattingEventArgs"/> that contains the event data.
    ''' </param>
    Private Sub DgvTherapyAlgorithmState_CellFormatting(
        sender As Object,
        e As DataGridViewCellFormattingEventArgs) Handles DgvTherapyAlgorithmState.CellFormatting

        Dim dgv As DataGridView = CType(sender, DataGridView)
        Dim key As String
        If e.Value IsNot Nothing AndAlso e.ColumnIndex = 2 Then
            key = dgv.Rows(index:=e.RowIndex).Cells(columnName:="key").Value.ToString
            Select Case key
                Case NameOf(TherapyAlgorithmState.AutoModeReadinessState),
                     NameOf(TherapyAlgorithmState.AutoModeShieldState),
                     NameOf(TherapyAlgorithmState.PlgmLgsState)

                    e.CellStyle.SetCellStyle(
                        align:=DataGridViewContentAlignment.MiddleLeft,
                        pad:=New Padding(all:=1))

                Case NameOf(TherapyAlgorithmState.SafeBasalDuration),
                     NameOf(TherapyAlgorithmState.WaitToCalibrateDuration)
                    Dim totalMinutes As Integer = CInt(e.Value)
                    Dim hours As Integer = totalMinutes \ 60
                    Dim minutes As Integer = totalMinutes Mod 60
                    e.Value = $"{hours}:{minutes:D2}"
                    e.CellStyle.SetCellStyle(
                        align:=DataGridViewContentAlignment.MiddleRight,
                        pad:=New Padding(left:=0, top:=1, right:=1, bottom:=1))
                Case Else
                    Exit Select
            End Select
        End If
        dgv.CellFormattingDefault(e)
    End Sub

    ''' <summary>
    '''  Handles the <see cref="DataGridView.ColumnAdded"/> event for the
    '''  <see cref="DgvTherapyAlgorithmState"/> DataGridView.
    '''  This event is raised when a new column is added to the DataGridView.
    '''  It sets the properties of the newly added column, such as sort mode,
    '''  visibility, and cell style.
    ''' </summary>
    ''' <param name="sender">
    '''  The source of the event, a <see cref="DataGridView"/> control.
    ''' </param>
    ''' <param name="e">
    '''  A <see cref="DataGridViewColumnEventArgs"/> that contains the event data.
    ''' </param>
    Private Sub DgvTherapyAlgorithmState_ColumnAdded(sender As Object, e As DataGridViewColumnEventArgs) _
        Handles DgvTherapyAlgorithmState.ColumnAdded

        Dim dgv As DataGridView = CType(sender, DataGridView)
        With e.Column
            .AutoSizeMode = AllCells
            .SortMode = NotSortable
            ' Column visibility is handled centrally (HideDataGridViewColumnsByName)
            e.DgvColumnAdded(
                cellStyle:=GetCellStyle(Of TherapyAlgorithmState)(.Name),
                forceReadOnly:=True,
                CType(dgv.DataSource, DataTable).Columns(.Index).Caption)
        End With
    End Sub

    ''' <summary>
    '''  Handles the <see cref="DataGridView.DataBindingComplete"/> event for the
    '''  <see cref="DgvTherapyAlgorithmState"/> DataGridView.
    '''  This event is raised when the data binding operation is complete.
    '''  It applies display names to the columns and clears any selection in the DataGridView.
    ''' </summary>
    ''' <param name="sender">
    '''  The source of the event, a <see cref="DataGridView"/> control.
    ''' </param>
    ''' <param name="e">
    '''  A <see cref="DataGridViewBindingCompleteEventArgs"/> that contains the event data.
    ''' </param>
    Private Sub DgvTherapyAlgorithmState_DataBindingComplete(sender As Object,
                                                             e As DataGridViewBindingCompleteEventArgs) _
        Handles DgvTherapyAlgorithmState.DataBindingComplete

        Dim dgv As DataGridView = CType(sender, DataGridView)
        dgv.ApplyDisplayNames(Of TherapyAlgorithmState)()
        dgv.ClearSelection()
        ' Signal that this binding finished so the form can clear busy cursor when all done.
        Me.BindingFinished(dgv)
    End Sub

#End Region ' Dgv Therapy Algorithm State Events

#Region "Dgv Time Change Events"

    ''' <summary>
    '''  Handles the <see cref="DataGridView.ColumnAdded"/> event for
    '''  the <see cref="DgvTimeChange"/> DataGridView.
    '''  This event is raised when a new column is added to the DataGridView.
    '''  It sets the properties of the newly added column, such as sort mode,
    '''  visibility, and cell style.
    ''' </summary>
    ''' <param name="sender">
    '''  The source of the event, a <see cref="DataGridView"/> control.
    ''' </param>
    ''' <param name="e">
    '''  A <see cref="DataGridViewCellFormattingEventArgs"/> that contains the event data.
    ''' </param>
    Private Sub DgvTimeChange_CellFormatting(sender As Object, e As DataGridViewCellFormattingEventArgs) _
        Handles DgvTimeChange.CellFormatting

        Dim dgv As DataGridView = CType(sender, DataGridView)
        Dim columnName As String = Nothing
        If Not DgvCellFormattingValidate(dgv, e, columnName) Then Return
        Try
            Select Case columnName
                Case NameOf(TimeChange.RecordNumber)
                    e.CellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter
                    dgv.CellFormattingDefault(e)

                Case NameOf(TimeChange.DisplayTimeAsString),
                     NameOf(TimeChange.TimestampAsString)
                    e.CellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter
                    dgv.CellFormattingDefault(e)

                Case NameOf(TimeChange.DisplayTime),
                     NameOf(TimeChange.Timestamp)
                    dgv.CellFormattingDateTime(e)

                Case NameOf(TimeChange.Kind),
                     NameOf(TimeChange.Type)
                    dgv.CellFormattingDefault(e)

                Case Else
                    dgv.CellFormattingDefault(e)
            End Select
        Catch ex As Exception
            Debugger.Break()
        End Try
    End Sub

    Private Sub DgvTimeChange_ColumnAdded(sender As Object, e As DataGridViewColumnEventArgs) _
        Handles DgvTimeChange.ColumnAdded

        Dim dgv As DataGridView = CType(sender, DataGridView)
        With e.Column
            .SortMode = NotSortable
            ' Column visibility is handled centrally (HideDataGridViewColumnsByName)
            e.DgvColumnAdded(
                cellStyle:=GetCellStyle(Of TimeChange)(.Name),
                forceReadOnly:=True,
                CType(dgv.DataSource, DataTable).Columns(.Index).Caption)
        End With
    End Sub

    Private Sub DgvTimeChange_DataBindingComplete(sender As Object, e As DataGridViewBindingCompleteEventArgs) _
        Handles DgvTimeChange.DataBindingComplete

        Dim dgv As DataGridView = CType(sender, DataGridView)
        HideDataGridViewColumnsByName(Of TimeChange)(dgv)
        dgv.ApplyDisplayNames(Of TimeChange)()
        dgv.ClearSelection()
        ' Signal that this binding finished so the form can clear busy cursor when all done.
        Me.BindingFinished(dgv)
    End Sub

#End Region ' Dgv Time Change Events

#End Region ' DataGridView Events

#Region "Form Events"

    Private Const WebView2RuntimeDownloadUrl As String =
        "https://developer.microsoft.com/microsoft-edge/webview2/#download-section"

    Private Shared Function IsWebView2RuntimeAvailable() As Boolean
        Try
            Return Not String.IsNullOrWhiteSpace(value:=CoreWebView2Environment.GetAvailableBrowserVersionString())
        Catch ex As WebView2RuntimeNotFoundException
            Return False
        End Try
    End Function

    Private Sub Form1_Activated(sender As Object, e As EventArgs) Handles MyBase.Activated
        If _fallbackLogTimer IsNot Nothing Then
            Me.RefreshFallbackLogStatus()
        End If
    End Sub

    ''' <summary>
    '''  Handles the <see cref="Form.FormClosing"/> event for the main form.
    '''  Performs cleanup tasks such as disposing of the notification icon
    ''' </summary>
    ''' <param name="sender">The source of the event, <see cref="Form"/>.</param>
    ''' <param name="e">
    '''  A <see cref="FormClosingEventArgs"/> that contains the event data.
    ''' </param>
    ''' <remarks>
    '''  Ensures proper resource cleanup before the application exits
    ''' </remarks>
    Private Sub Form1_FormClosing(sender As Object, e As FormClosingEventArgs) Handles MyBase.FormClosing
        _fallbackLogTimer?.Stop()
        CleanUp()
        Me.NotifyIcon1?.Dispose()
        Me.NotifyIcon1 = Nothing
        End
    End Sub

    ''' <summary>
    '''  Main form for the CareLink™ application.
    '''  Handles initialization, event wiring, chart setup, DataGridView formatting,
    '''  and user interaction logic.
    ''' </summary>
    ''' <param name="sender">The source of the event, <see cref="Form"/>.</param>
    ''' <param name="e">The EventArgs containing the event data.</param>
    ''' <remarks>
    '''  This form manages the primary UI, including charts, data grids,
    '''  user settings, and notification icons.
    '''  It coordinates loading and saving user data, updating UI elements,
    '''  and responding to user and system events.
    ''' </remarks>
    Private Sub Form1_Load(sender As Object, e As EventArgs) Handles MyBase.Load
        Me.InitializeFallbackLogStatus()
        AddHandler _refreshDeviceSettingsMenu.Click, AddressOf Me.RefreshDeviceSettingsMenu_Click
        Me.MenuStartHere.DropDownItems.Insert(
            index:=Me.MenuStartHere.DropDownItems.IndexOf(Me.MenuStartManuallyImportDeviceSettings),
            value:=_refreshDeviceSettingsMenu)

        If My.Settings.UpgradeRequired Then
            My.Settings.Upgrade()
            My.Settings.UpgradeRequired = False
            My.Settings.Save()
        End If
        Encoding.RegisterProvider(provider:=CodePagesEncodingProvider.Instance)
        Me.StatusStripDotNetVersion.Text = RuntimeInformation.FrameworkDescription
        If Not Directory.Exists(path:=GetProjectDataDirectory()) Then
            Dim lastError As String = $"Can't create required project directories!"
            Directory.CreateDirectory(path:=GetProjectDataDirectory())
            Directory.CreateDirectory(path:=GetSettingsDirectory())
        End If

        If Not Directory.Exists(path:=GetSettingsDirectory()) Then
            Directory.CreateDirectory(path:=GetSettingsDirectory())
        End If

        If File.Exists(path:=GetAllUsersCsvPath()) Then
            s_allUserSettingsData.LoadUserRecords()
        Else
            My.Settings.AutoLogin = False
        End If

        s_showLogger = Debugger.IsAttached
        InitLogger(show:=s_showLogger)
        LogMessage(message:="Application started in DEBUG mode.")
        Try
            ErrorLookups = New PersistentLookups()
        Catch ex As Exception
            MessageBox.Show(owner:=Me,
                            text:=$"Could not load the error lookup data: {ex.Message}",
                            caption:="Error lookup error",
                            buttons:=MessageBoxButtons.OK,
                            icon:=MessageBoxIcon.Error)

            Me.Close()
        End Try

        PreloadBitmaps()

        Me.CalibrationDueImage.UpdatePictureBox(imageId:=ImageEnum.CalibrationUnavailable)

        Me.InsulinLevelPictureBox.UpdatePictureBox(imageId:=ImageEnum.ReservoirRemainsOver85Percent)
        Me.SmartGuardShieldPictureBox.UpdatePictureBox(imageId:=ImageEnum.SmartGuardShield)
        Me.TransmitterBatteryPictureBox.UpdatePictureBox(imageId:=ImageEnum.PumpConnectivityToSimpleraOK)
        Me.SensorTimeLeftPictureBox.UpdatePictureBox(imageId:=ImageEnum.SensorLifeOK)
        Me.PumpBatteryPictureBox.UpdatePictureBox(imageId:=ImageEnum.PumpBatteryFlexMaster)

        Me.MenuViewShowChartLegends.Checked = My.Settings.SystemShowLegends
        Me.MenuOptionsSpeechHelpShown.Checked = My.Settings.SystemSpeechHelpShown
        Me.InitializeDgvCareLinkUsers(dgv:=Me.DgvCareLinkUsers)
        s_formLoaded = True
        Me.MenuOptionsAudioAlerts.Checked = My.Settings.SystemAudioAlertsEnabled
        Me.MenuOptionsSpeechRecognitionEnabled.Checked = My.Settings.SystemSpeechRecognitionThreshold < 1
        Me.SetSpeechRecognitionConfidenceThreshold()
        Me.MenuOptionsConfigureTiTR.Text = $"Configure TiTR ({My.Forms.OptionsConfigureTiTR.GetTiTrMsg()})..."
        AddHandler My.Settings.SettingChanging, AddressOf Me.MySettings_SettingChanging

        If File.Exists(path:=GetGraphColorsFileNameWithPath()) Then
            GetColorDictionaryFromFile()
        Else
            WriteColorDictionaryToFile()
        End If

        Me.InsulinTypeLabel.Text = s_insulinTypes.Keys(index:=1)

        Me.MenuHelpShowControlPositions.Visible = Debugger.IsAttached
    End Sub

    ''' <summary>
    '''  Handles the <see cref="Form.Resize"/> event for the main form.
    '''  This event is raised when the form is resized.
    '''  It checks if the form is minimized and shows a notification icon if it is.
    ''' </summary>
    ''' <param name="sender">The source of the event, <see cref="Form"/>.</param>
    ''' <param name="e">The EventArgs containing the event data.</param>
    ''' <remarks>
    '''  This event is used to manage the visibility of the notification
    '''  icon when the form is minimized.
    ''' </remarks>
    Private Sub Form1_Resize(sender As Object, e As EventArgs) Handles MyBase.Resize
        If Me.WindowState = FormWindowState.Minimized Then
            Me.NotifyIcon1.Visible = True
            If Me.NotifyIcon1.BalloonTipText.Length > 0 Then
                Me.NotifyIcon1.ShowBalloonTip(timeout:=1000)
            End If
        End If
    End Sub

    ''' <summary>
    '''  Handles the <see cref="Form.Shown"/> event for the main form.
    '''  This event is raised when the form is first shown.
    '''  It performs additional initialization tasks such as setting up labels,
    '''  checking for updates, and loading data.
    ''' </summary>
    ''' <param name="sender">The source of the event, <see cref="Form"/>.</param>
    ''' <param name="e">The EventArgs containing the event data.</param>
    ''' <remarks>
    '''  This event is used to finalize the setup of the form after it has been
    '''  displayed to the user.
    ''' </remarks>
    Private Async Sub Form1_Shown(sender As Object, e As EventArgs) Handles MyBase.Shown
        If Not IsWebView2RuntimeAvailable() Then
            Dim result As DialogResult =
                MessageBox.Show(
                    text:="The Microsoft Edge WebView2 Runtime is required for CareLink login and was not found. " &
                          "Open Microsoft's download page to install the Evergreen Runtime? " &
                          "Install it, then restart CareLink.",
                    caption:="WebView2 Runtime Required",
                    buttons:=MessageBoxButtons.YesNo,
                    icon:=MessageBoxIcon.Warning)

            If result = DialogResult.Yes Then
                Try
                    Dim startInfo As New ProcessStartInfo(fileName:=WebView2RuntimeDownloadUrl) With {
                        .UseShellExecute = True}
                    Process.Start(startInfo)
                Catch ex As Win32Exception
                    MessageBox.Show(
                        text:=$"Could not open the WebView2 Runtime download page: {ex.Message}",
                        caption:="Unable to Open Download Page",
                        buttons:=MessageBoxButtons.OK,
                        icon:=MessageBoxIcon.Error)
                Catch ex As InvalidOperationException
                    MessageBox.Show(
                        text:=$"Could not open the WebView2 Runtime download page: {ex.Message}",
                        caption:="Unable to Open Download Page",
                        buttons:=MessageBoxButtons.OK,
                        icon:=MessageBoxIcon.Error)
                End Try
            End If

            Application.Exit()
            Return
        End If

        Me.Fix(c:=Me)
        Me.CurrentSgLabel.Parent = Me.SmartGuardShieldPictureBox
        Me.CurrentSgLabel.CenterLabelOnParent
        Me.ShieldUnitsLabel.Parent = Me.SmartGuardShieldPictureBox
        Me.ShieldUnitsLabel.CenterLabelOnParent
        Me.ShieldUnitsLabel.BackColor = Color.Transparent
        Me.SensorMessageLabel.Parent = Me.SmartGuardShieldPictureBox
        Me.SensorMessageLabel.CenterLabelOnParent
        Me.SensorDaysLeftLabel.BackColor = Color.Transparent
        Me.SensorDaysLeftLabel.Parent = Me.SensorTimeLeftPictureBox
        Me.SensorDaysLeftLabel.ForeColor = Color.Black
        Me.PositionSensorDaysLabel()
        Me.SensorTimeLeftPictureBox.CenterXOnParent()

        Me.InfusionSetInitialize()

        s_useLocalTimeZone = My.Settings.UseLocalTimeZone
        Me.MenuOptionsUseLocalTimeZone.Checked = s_useLocalTimeZone
        Dim selectTimeZone As New ToolStripMenuItem(text:="Select Patient Time Zone...")
        AddHandler selectTimeZone.Click, AddressOf Me.SelectPatientTimeZone_Click
        Me.MenuOptions.DropDownItems.Insert(index:=Me.MenuOptions.DropDownItems.IndexOf(value:=Me.MenuOptionsUseLocalTimeZone) + 1,
                                            value:=selectTimeZone)

        Me.ToolTip1.SetToolTip(control:=Me.TirComplianceLabel, caption:=CheckComplianceValues)
        Me.ToolTip1.SetToolTip(control:=Me.LowTirComplianceLabel, caption:=TirToolTip)
        Me.ToolTip1.SetToolTip(control:=Me.HighTirComplianceLabel, caption:=TirToolTip)

        Me.ToolTip2.AutoPopDelay = 5000   ' Tooltip stays visible for 5 seconds
        Me.ToolTip2.InitialDelay = 500    ' Delay before showing tooltip
        Me.ToolTip2.ReshowDelay = 200     ' Delay before re-showing tooltip
        Me.ToolTip2.ShowAlways = False    ' Show only if form is active

        Me.PositionControlsInPanel()

        Me.NotifyIcon1.Visible = True
        Application.DoEvents()
        CheckForUpdatesAsync(reportSuccessfulResult:=False)

        If Await OptionalLoginUpdateDataAsync(owner:=Me,
                                              updateAllTabs:=False,
                                              fileToLoad:=FileToLoadOptions.NewUser) Then

            Me.UpdateAllTabPages(fromFile:=False)
        End If
    End Sub

    ''' <summary>
    '''  Handles the <see cref="Button.Click"/> event for
    '''  the <see cref="SerialNumberButton"/> control.
    '''  It switches to the Serial Number tab and scrolls to the last row
    '''  in the DataGridView. Highlights the row containing
    '''  "<see cref="medicalDeviceInformation"/>" in the second column.
    ''' </summary>
    ''' <param name="sender">
    '''  The source of the event, typically the SerialNumberButton.
    ''' </param>
    ''' <param name="e">An <see cref="EventArgs"/> that contains the event data.</param>
    ''' <remarks>
    '''  This event is used to navigate to the Serial Number tab and
    '''  focus on the relevant data.
    ''' </remarks>
    Private Sub SerialNumberButton_Click(sender As Object, e As EventArgs) _
        Handles SerialNumberButton.Click

        Me.TabControlPage1.SelectedIndex = 3
        Me.TabControlPage1.Visible = True
        Dim dgv As DataGridView = CType(Me.TabControlPage1.TabPages(index:=3).Controls(index:=0), DataGridView)
        For Each row As DataGridViewRow In dgv.Rows
            If row.Cells(index:=1).FormattedValue.ToString.StartsWithNoCase(value:="medicalDeviceInformation") Then
                dgv.CurrentCell = dgv.Rows(row.Index).Cells(index:=1)
                _dgvSummaryPrevRowIndex = dgv.CurrentCell.RowIndex
                _dgvSummaryPrevColIndex = dgv.CurrentCell.ColumnIndex
                dgv.Rows(row.Index).Selected = True
                dgv.FirstDisplayedScrollingRowIndex = row.Index
                Exit For
            End If
        Next
    End Sub

    Private Sub ShowControlPositions()
        Dim data As List(Of ControlInfo) =
            GetAllControlsAndNative(root:=Me.TabControlPage1)
        Dim f As New ControlPositionsForm()
        f.DgvControlPositions.AutoGenerateColumns = True
        f.DgvControlPositions.DataSource = data
        f.DgvControlPositions.ConfigureContentColumnSizing()
        f.Show()
    End Sub

#End Region ' Form Events

#Region "Form1 Menu Events"

#Region "Start Here Menu Events"

    Private Sub FallbackLogStatus_Click(sender As Object, e As EventArgs)
        If Not String.IsNullOrEmpty(value:=FallbackLogFailure) Then
            MessageBox.Show(owner:=Me,
                            text:=FallbackLogFailure,
                            caption:="Fallback log error",
                            buttons:=MessageBoxButtons.OK,
                            icon:=MessageBoxIcon.Warning)
        End If
        Me.ShowCleanupFilesDialog()
    End Sub

    Private Sub FallbackLogTimer_Tick(sender As Object, e As EventArgs)
        _fallbackLogPollTicks += 1
        If _lastFallbackLogVersion <> FallbackLogVersion OrElse
           _fallbackLogPollTicks >= 10 Then

            _fallbackLogPollTicks = 0
            Me.RefreshFallbackLogStatus()
        End If
    End Sub

    Private Sub InitializeFallbackLogStatus()
        Me.StatusStrip1.ShowItemToolTips = True
        Me.StatusStrip1.Items.Insert(index:=Me.StatusStrip1.Items.IndexOf(Me.StatusStripDotNetVersion),
                                     value:=_fallbackLogStatus)
        AddHandler _fallbackLogStatus.Click, AddressOf Me.FallbackLogStatus_Click
        Try
            CleanupFallbackLogs(logFolder:=s_fallbackLogFolder,
                                referenceDate:=Date.UtcNow)
        Catch ex As Exception When TypeOf ex Is IOException OrElse
                                   TypeOf ex Is UnauthorizedAccessException OrElse
                                   TypeOf ex Is Security.SecurityException OrElse
                                   TypeOf ex Is AggregateException
            RecordFallbackLogFailure(operation:="Could not clean up old fallback logs",
                                     ex)
        End Try

        Me.RefreshFallbackLogStatus()
        _fallbackLogTimer = New System.Windows.Forms.Timer(container:=components) With {
            .Interval = 1000}
        AddHandler _fallbackLogTimer.Tick, AddressOf Me.FallbackLogTimer_Tick
        _fallbackLogTimer.Start()
    End Sub

    ''' <summary>
    '''  Handles the <see cref="Form.Click"/> event for the Start Here menu item.
    '''  This event is raised when the Start Here menu item is clicked.
    '''  It opens the Start Here dialog to guide the user through the initial setup process.
    ''' </summary>
    ''' <param name="sender">The source of the event, a ToolStripMenuItem control.</param>
    ''' <param name="e">An EventArgs that contains the event data.</param>
    Private Sub MenuStartCleanUpObsoleteFiles_Click(sender As Object, e As EventArgs) _
        Handles MenuStartCleanUpObsoleteFiles.Click

        Me.ShowCleanupFilesDialog()
    End Sub

    ''' <summary>
    '''  Handles the <see cref="Form.Click"/> event for the Exit menu item.
    '''  This event is raised when the Exit menu item is clicked.
    '''  It closes the application.
    ''' </summary>
    ''' <param name="sender">The source of the event, a ToolStripMenuItem control.</param>
    ''' <param name="e">An EventArgs that contains the event data.</param>
    Private Sub MenuStartExit_Click(sender As Object, e As EventArgs) Handles MenuStartExit.Click
        Me.Close()
    End Sub

    ''' <summary>
    '''  Handles the <see cref="MenuStartHere.DropDownOpening"/> event for
    '''  the Start Here menu. This event is raised when the Start Here menu
    '''  is about to be displayed. It enables or disables menu items
    '''  based on the current state of the application.
    ''' </summary>
    ''' <param name="sender">
    '''  The source of the event, a ToolStripMenuItem control.
    ''' </param>
    ''' <param name="e">An EventArgs that contains the event data.</param>
    Private Sub MenuStartHere_DropDownOpening(sender As Object, e As EventArgs) Handles MenuStartHere.DropDownOpening
        Dim debuggerIsAttached As Boolean = Debugger.IsAttached
        Me.MenuStartLoadExceptionReport.Available = debuggerIsAttached
        Me.MenuStartLoadExceptionReport.Visible = debuggerIsAttached

        Me.MenuStartUseLastFile.Available = debuggerIsAttached
        Me.MenuStartUseLastFile.Visible = debuggerIsAttached

        Me.MenuStartUseTestData.Available = debuggerIsAttached
        Me.MenuStartUseTestData.Visible = debuggerIsAttached

        Dim path As String = GetProjectDataDirectory()
        Me.MenuStartLoadSavedDataFile.Enabled =
            debuggerIsAttached AndAlso
            AnyMatchingFiles(path, searchPattern:=$"CareLink*.json")

        Me.MenuStartSaveSnapshot.Enabled = Not IsPatientDataEmpty()

        Dim enabled As Boolean =
            debuggerIsAttached AndAlso
            File.Exists(path:=GetLastDownloadFileWithPath)
        Me.MenuStartUseLastFile.Enabled = enabled
        enabled = debuggerIsAttached AndAlso
                  AnyMatchingFiles(path, searchPattern:=$"{BaseErrorReportName}*.txt")
        Me.MenuStartLoadExceptionReport.Available = enabled

        Dim userName As String = GetUserName()
        If String.IsNullOrWhiteSpace(value:=userName) Then
            Me.MenuViewPumpSetup.Enabled = False
        Else
            Dim userPdfExists As Boolean =
                AnyMatchingFiles(path:=GetSettingsDirectory(), searchPattern:=$"{userName}Settings.pdf")
            Me.MenuViewPumpSetup.Enabled =
                userPdfExists AndAlso
                CurrentPdf IsNot Nothing AndAlso
                CurrentPdf.IsValid
        End If

        enabled = Directory.GetFiles(path:=GetDownloadsDirectory(),
                                     searchPattern:=$"*.pdf").Length > 0
        Me.MenuStartManuallyImportDeviceSettings.Enabled = enabled
        _refreshDeviceSettingsMenu.Enabled = Client IsNot Nothing AndAlso Client.LoggedIn AndAlso
                                             Not My.Settings.CareLinkPartner

        Me.MenuStartHere.DropDownItems.UpdateSeparators()

        ' The menu item For cleaning up obsolete files
        ' (MenuStartCleanUpObsoleteFiles) is only enabled,
        ' when the application Is the only instance running, as a safety precaution.
        Me.MenuStartCleanUpObsoleteFiles.Enabled = Process.GetProcessesByName(processName:=_processName).Length = 1
    End Sub

    ''' <summary>
    '''  Handles the <see cref="Form.Click"/> event for the Use Exception Report menu item.
    '''  This event is raised when the Use Exception Report menu item is clicked.
    '''  It allows the user to load a saved error report file and process it.
    ''' </summary>
    ''' <param name="sender">The source of the event, a ToolStripMenuItem control.</param>
    ''' <param name="e">An EventArgs that contains the event data.</param>
    ''' <remarks>
    '''  The user can select an error report file to load and process.
    ''' </remarks>
    Private Sub MenuStartLoadExceptionReport_Click(sender As Object, e As EventArgs) _
        Handles MenuStartLoadExceptionReport.Click

        Dim fileList As String() = Directory.GetFiles(
            path:=GetProjectDataDirectory(),
            searchPattern:=$"{BaseErrorReportName}*.txt")
        Using openFileDialog1 As New System.Windows.Forms.OpenFileDialog With {
            .AddExtension = True,
            .AddToRecent = False,
            .CheckFileExists = True,
            .CheckPathExists = True,
            .DefaultExt = "txt",
            .FileName = If(fileList.Length > 0,
                           Path.GetFileName(path:=fileList(0)),
                           "CareLink"),
            .Filter = $"Error files (*.txt)|{BaseErrorReportName}*.txt",
            .InitialDirectory = GetProjectDataDirectory(),
            .Multiselect = False,
            .ReadOnlyChecked = True,
            .RestoreDirectory = True,
            .ShowPreview = False,
            .SupportMultiDottedExtensions = False,
            .Title = $"Select CareLink™ saved snapshot to load",
            .ValidateNames = True}

            If openFileDialog1.ShowDialog(owner:=Me) = DialogResult.OK Then
                Try
                    Dim fileNameWithPath As String = openFileDialog1.FileName
                    SetServerUpdateTimer(Start:=False)
                    If File.Exists(path:=fileNameWithPath) Then
                        ExceptionHandlerDialog.ReportNameWithPath = fileNameWithPath
                        If ExceptionHandlerDialog.ShowDialog(owner:=Me) = DialogResult.OK Then
                            ExceptionHandlerDialog.ReportNameWithPath = EmptyString
                            Try
                                Dim json As String = ExceptionHandlerDialog.LocalRawData
                                Dim pde As JsonElement
                                Try
                                    pde = json.FromJson(Of JsonElement)()
                                Catch ex As Exception
                                    Const message As String = "Failed to parse patient data from file."
                                    Throw New ApplicationException(message)
                                End Try
                                s_circularOADateBuffer.Clear()
                                PatientDataElement = pde
                                DeserializePatientElement()
                                _livePollingEnabled = False
                                _livePolling.Reset()
                                Me.TabControlPage2.Visible = True
                                Me.TabControlPage1.Visible = True
                            Catch ex As Exception
                                Dim str As String = ex.DecodeException()
                                MessageBox.Show(text:=$"Error reading data file. Original error: {str}")
                            End Try
                            Const fuzzy As Boolean = True
                            CurrentDateCulture =
                                openFileDialog1.FileName.ExtractCulture(FixedPart:="CareLink", fuzzy)

                            Me.MenuShowMiniDisplay.Visible = Debugger.IsAttached
                            Dim file As String = Path.GetFileName(fileNameWithPath)
                            Me.Text = $"{SavedTitle} Using file {file}"
                            Dim epochDateTime As Date =
                                PreviousMedicalDeviceDataUpdateServerTime.Epoch2PumpDateTime
                            Dim msg As String = epochDateTime.ToShortDateTime
                            Me.SetLastUpdateTime(msg,
                                                 suffixMessage:="from file",
                                                 highLight:=epochDateTime.IsDaylightSavingTime)
                            SetUpCareLinkUser()

                            Dim subName As String = NameOf(UpdateAllTabPages)
                            Try
                                Me.UpdateAllTabPages(fromFile:=True)
                            Catch ex As Exception
                                MessageBox.Show(
                                    text:=$"Error in {subName}. Original error: {ex.Message}")
                            End Try
                        End If
                    End If
                Catch ex As Exception
                    Dim str As String = ex.DecodeException()
                    MessageBox.Show(
                        text:=$"Cannot read file from disk. Original error: {str}")
                End Try
            End If
        End Using
    End Sub

    ''' <summary>
    '''  Handles the <see cref="Form.Click"/> event for the
    '''  Manually Import Device Settings menu item.
    '''  This event is used to prompt the user to select a settings PDF file for import.
    ''' </summary>
    ''' <param name="sender">
    '''  The source of the event, a <see cref="ToolStripMenuItem"/> control.
    ''' </param>
    ''' <param name="e">An EventArgs that contains the event data.</param>
    Private Sub MenuStartManuallyImportDeviceSettings_Click(sender As Object, e As EventArgs) _
        Handles MenuStartManuallyImportDeviceSettings.Click

        Dim folder As String = Environment.GetFolderPath(folder:=Environment.SpecialFolder.UserProfile)
        Dim initialDirectory As String = $"{folder}\Downloads\"
        Using openFileDialog1 As New System.Windows.Forms.OpenFileDialog With {
            .AddExtension = True,
            .AddToRecent = False,
            .CheckFileExists = True,
            .CheckPathExists = True,
            .DefaultExt = "pdf",
            .Filter = "Settings file (*.pdf)|*.pdf",
            .InitialDirectory = initialDirectory,
            .Multiselect = False,
            .ReadOnlyChecked = True,
            .RestoreDirectory = True,
            .ShowPreview = False,
            .SupportMultiDottedExtensions = False,
            .Title = $"Select downloaded CareLink™ Settings file.",
            .ValidateNames = True}

            If openFileDialog1.ShowDialog(owner:=Me) <> DialogResult.OK Then
                Return
            End If
            Try
                Me.CursorStarted(pumpMessages:=True)
                Try
                    Dim pdfSettingsRecord As New PdfSettingsRecord(
                        pdfFilePath:=openFileDialog1.FileName)
                    If pdfSettingsRecord.IsValid Then
                        File.Move(sourceFileName:=openFileDialog1.FileName,
                                  destFileName:=GetUserPdfPath(),
                                  overwrite:=True)
                        Exit Sub
                    Else
                        MsgBox(heading:="Device Settings PDF file is invalid",
                               prompt:=pdfSettingsRecord.ParseError,
                               buttonStyle:=MsgBoxStyle.OkOnly,
                               title:="Invalid Settings PDF File")
                    End If
                Finally
                    Me.CursorFinished(pumpMessages:=True)
                End Try
            Catch ex As IOException
                MessageBox.Show(owner:=Me, text:=$"Could not import the PDF file: {ex.Message}",
                                caption:="PDF Import Error", buttons:=MessageBoxButtons.OK, icon:=MessageBoxIcon.Error)
            Catch ex As UnauthorizedAccessException
                MessageBox.Show(owner:=Me, text:=$"Could not import the PDF file: {ex.Message}",
                                caption:="PDF Import Error", buttons:=MessageBoxButtons.OK, icon:=MessageBoxIcon.Error)
            End Try
        End Using
    End Sub

    ''' <summary>
    '''  Handles the <see cref="Form.Click"/> event for the Save Snapshot File menu item.
    '''  This event is raised when the Save Snapshot File menu item is clicked.
    '''  It saves the current patient data to a JSON file.
    ''' </summary>
    ''' <param name="sender">The source of the event, a ToolStripMenuItem control.</param>
    ''' <param name="e">An EventArgs that contains the event data.</param>
    ''' <remarks>
    '''  The saved file will have a unique name based on the current date and time.
    ''' </remarks>
    Private Sub MenuStartSaveSnapshot_Click(sender As Object, e As EventArgs) Handles MenuStartSaveSnapshot.Click
        If IsPatientDataEmpty() Then Exit Sub
        Dim path As String =
            GetUniqueDataFileName(baseName:=BaseSnapshotName,
                                  cultureName:=CurrentDateCulture.Name,
                                  extension:="json",
                                  mustBeUnique:=True).WithPath
        File.WriteAllTextAsync(path, contents:=CleanPatientData())
    End Sub

    ''' <summary>
    '''  Handles the <see cref="Form.Click"/> event for the Use Saved Data File menu item.
    '''  This event is raised when the Use Saved Data File menu item is clicked.
    '''  It allows the user to load a saved data file and update the application
    '''  state accordingly.
    ''' </summary>
    ''' <param name="sender">The source of the event, a ToolStripMenuItem control.</param>
    ''' <param name="e">An EventArgs that contains the event data.</param>
    ''' <remarks>
    '''  The user can select a saved data file to load and process.
    ''' </remarks>
    Private Async Sub MenuStartUseDataFile_Click(sender As Object, e As EventArgs) _
              Handles MenuStartLoadSavedDataFile.Click

        Dim success As Boolean =
            Await OptionalLoginUpdateDataAsync(owner:=Me,
                                               updateAllTabs:=True,
                                               fileToLoad:=FileToLoadOptions.Snapshot)
        Me.MenuStartLoadSavedDataFile.Enabled = Not success
    End Sub

    ''' <summary>
    '''  Handles the <see cref="Form.Click"/> event for the Use Last Saved File menu item.
    '''  This event is raised when the Use Last Saved File menu item is clicked.
    '''  It loads the last saved data file and updates the application state accordingly.
    ''' </summary>
    ''' <param name="sender">The source of the event, a ToolStripMenuItem control.</param>
    ''' <param name="e">An EventArgs that contains the event data.</param>
    ''' <remarks>
    '''  The last saved file will be loaded and processed to update the application state.
    ''' </remarks>
    Private Async Sub MenuStartUseLastSaved_Click(sender As Object, e As EventArgs) Handles MenuStartUseLastFile.Click
        Dim success As Boolean = Await OptionalLoginUpdateDataAsync(owner:=Me,
                                         updateAllTabs:=True,
                                         fileToLoad:=FileToLoadOptions.LastSaved)
        Me.MenuStartSaveSnapshot.Enabled = Not success
    End Sub

    ''' <summary>
    '''  Handles the <see cref="Form.Click"/> event for the User Login menu item.
    '''  This event is raised when the User Login menu item is clicked.
    '''  It allows the user to log in to their CareLink™ account and
    '''  update the application state accordingly.
    ''' </summary>
    ''' <param name="sender">The source of the event, a ToolStripMenuItem control.</param>
    ''' <param name="e">An EventArgs that contains the event data.</param>
    ''' <remarks>
    '''  The user will be prompted to log in, and their data will be updated
    '''  based on their account information.
    ''' </remarks>
    Private Async Sub MenuStartUserLogin_Click(sender As Object, e As EventArgs) Handles MenuStartUserLogin.Click
        Dim success As Boolean =
            Await OptionalLoginUpdateDataAsync(owner:=Me,
                                               updateAllTabs:=True,
                                               fileToLoad:=FileToLoadOptions.NewUser)
    End Sub

    ''' <summary>
    '''  Handles the <see cref="Form.Click"/> event for the Use Test Data menu item.
    '''  This event is raised when the Use Test Data menu item is clicked.
    '''  It loads test data into the application and updates the state accordingly.
    ''' </summary>
    ''' <param name="sender">The source of the event, a ToolStripMenuItem control.</param>
    ''' <param name="e">An EventArgs that contains the event data.</param>
    ''' <remarks>
    '''  The test data will be loaded and processed to simulate a CareLink™ environment.
    ''' </remarks>
    Private Async Sub MenuStartUseTestData_Click(sender As Object, e As EventArgs) Handles MenuStartUseTestData.Click
        Dim success As Boolean =
            Await OptionalLoginUpdateDataAsync(owner:=Me,
                                               updateAllTabs:=True,
                                               fileToLoad:=FileToLoadOptions.TestData)
        Me.MenuStartSaveSnapshot.Enabled = Not success
    End Sub

    Private Sub MenuView_DropDownOpening(sender As Object, e As EventArgs) Handles MenuView.DropDownOpening
        Dim debuggerIsAttached As Boolean = Debugger.IsAttached

        Dim show As Boolean = debuggerIsAttached OrElse Not PatientDataElement.IsEmpty

        Me.MenuViewRawJsonData.Enabled = show
        Dim pdfIsValid As Boolean = CurrentPdf IsNot Nothing AndAlso CurrentPdf.IsValid
        Me.MenuViewPumpSetup.Enabled = show OrElse pdfIsValid
    End Sub

    ''' <summary>
    '''  Handles the <see cref="Form.Click"/> event for the Show Pump Setup menu item.
    '''  This event is raised when the Show Pump Setup menu item is clicked.
    '''  It opens a dialog to display the pump setup information from
    '''  the user's settings PDF file.
    ''' </summary>
    ''' <param name="sender">The source of the event, a ToolStripMenuItem control.</param>
    ''' <param name="e">An EventArgs that contains the event data.</param>
    Private Sub MenuViewShowPumpSetup_Click(sender As Object, e As EventArgs) Handles MenuViewPumpSetup.Click
        If File.Exists(path:=GetUserPdfPath()) Then
            If CurrentPdf Is Nothing Then
                CurrentPdf = New PdfSettingsRecord(pdfFilePath:=GetUserPdfPath())
            End If
            If Not CurrentPdf.IsValid Then
                MsgBox(heading:="Device Settings PDF file is invalid",
                       prompt:=CurrentPdf.ParseError,
                       buttonStyle:=MsgBoxStyle.OkOnly,
                       title:="Invalid Settings PDF File")
                Return
            End If
            SetServerUpdateTimer(Start:=False)
            Try
                Using dialog As New PumpSetupInstructionsDialog
                    dialog.Pdf = CurrentPdf
                    dialog.ShowDialog(owner:=Me)
                End Using
            Finally
                SetServerUpdateTimer(Start:=True, interval:=RefreshRate1Min)
            End Try
        Else
            MsgBox(heading:=$"Device Setting PDF file Is missing!",
                   prompt:=GetUserPdfPath(),
                   buttonStyle:=MsgBoxStyle.OkOnly,
                   title:="Missing Settings PDF File")
        End If
    End Sub

    Private Sub MenuViewShowRawJsonData_Click(sender As Object, e As EventArgs) Handles MenuViewRawJsonData.Click
        Dim rawDataDialog As New RawDataViewerDialog(prevJson:=PreviousPatientDataElement, json:=PatientDataElement)
        rawDataDialog.ShowDialog(owner:=My.Forms.Form1)
    End Sub

    Private Sub RefreshDeviceSettingsMenu_Click(sender As Object, e As EventArgs)
        Dim timerWasRunning As Boolean = SetServerUpdateTimer(Start:=False)
        Try
            If RefreshDeviceSettingsReport(owner:=Me) Then
                MessageBox.Show(owner:=Me,
                                text:="The Device Settings report was refreshed. " &
                                      "Existing pump configuration settings were not changed.",
                                caption:="Device Settings Report",
                                buttons:=MessageBoxButtons.OK,
                                icon:=MessageBoxIcon.Information)
            End If
        Finally
            SetServerUpdateTimer(Start:=timerWasRunning)
        End Try
    End Sub

    Private Sub RefreshFallbackLogStatus()
        _lastFallbackLogVersion = FallbackLogVersion
        Me.RefreshFallbackLogStatus(logFolder:=s_fallbackLogFolder,
                                    failure:=FallbackLogFailure)
    End Sub

    Private Sub ShowCleanupFilesDialog()
        If Process.GetProcessesByName(processName:=_processName).Length <> 1 Then
            MessageBox.Show(owner:=Me,
                            text:="Close other CareLink instances before cleaning up files.",
                            caption:="Cleanup unavailable",
                            buttons:=MessageBoxButtons.OK,
                            icon:=MessageBoxIcon.Information)
            Return
        End If

        Try
            Using dialog As New CleanupStaleFilesDialog With {
                .Text = "Cleanup Obsolete Files"}

                dialog.ShowDialog(owner:=Me)
            End Using
        Finally
            Me.RefreshFallbackLogStatus()
        End Try
    End Sub

    Friend Sub RefreshFallbackLogStatus(logFolder As String,
                                        failure As String)
        Dim hasLogs As Boolean = False
        Try
            hasLogs = GetFallbackLogFiles(logFolder).Length > 0
        Catch ex As Exception When TypeOf ex Is IOException OrElse
                                   TypeOf ex Is UnauthorizedAccessException OrElse
                                   TypeOf ex Is Security.SecurityException
            failure = $"Could not list fallback logs: {ex.Message}"
            Trace.TraceError(message:=failure)
        End Try

        _fallbackLogStatus.Visible = hasLogs OrElse Not String.IsNullOrEmpty(value:=failure)
        _fallbackLogStatus.ToolTipText = If(String.IsNullOrEmpty(value:=failure),
                                            "Fallback logs are available. Click to clean them up.",
                                            failure)
        _fallbackLogStatus.AccessibleDescription = _fallbackLogStatus.ToolTipText
    End Sub

#End Region ' Start Here Menu Events

#Region "Options Menu Events"

    ''' <summary>
    '''  Gets the selected speech recognition minimum confidence headerText from the menu.
    ''' </summary>
    ''' <returns>
    '''  The selected confidence headerText as a <see cref="Double"/>.
    '''  Returns 100 if no item is checked or no numeric headerText is found.
    ''' </returns>
    Private Function GetSpeechConfidenceValue() As Double
        For Each item As ToolStripMenuItem In Me.MenuOptionsSpeechRecognitionEnabled.DropDownItems
            If IsNumeric(Expression:=item.Text) AndAlso item.Checked Then
                Return CDbl(item.Text)
            End If
        Next
        Return 100
    End Function

    ''' <summary>
    '''  Handles the <see cref="MenuOptions.DropDownOpening"/> event
    '''  for the <see cref="MenuOptions"/> menu. Enables or disables the Edit Pump Settings
    '''  menu item based on user name.
    ''' </summary>
    ''' <param name="sender">The source of the event.</param>
    ''' <param name="e">The event data.</param>
    <DebuggerNonUserCode()>
    Private Sub MenuOptions_DropDownOpening(sender As Object, e As EventArgs) Handles MenuOptions.DropDownOpening
        Me.MenuOptionsEditPumpSettings.Enabled = Not String.IsNullOrWhiteSpace(value:=CurrentUser?.UserName)
    End Sub

    ''' <summary>
    '''  Handles the <see cref="MenuOptionsAudioAlerts.Click"/> event.
    '''  This event is raised when the Audio Alerts menu item is clicked.
    '''  It toggles the audio alerts setting and initializes or
    '''  cancels speech recognition accordingly.
    ''' </summary>
    ''' <param name="sender">The source of the event, a ToolStripMenuItem control.</param>
    ''' <param name="e">An EventArgs that contains the event data.</param>
    Private Sub MenuOptionsAudioAlerts_Click(sender As Object, e As EventArgs) _
        Handles MenuOptionsAudioAlerts.Click
        Dim playAudioAlerts As Boolean = Me.MenuOptionsAudioAlerts.Checked
        My.Settings.SystemAudioAlertsEnabled = playAudioAlerts
        My.Settings.Save()
        If playAudioAlerts Then
            Me.MenuOptionsSpeechRecognitionEnabled.Enabled = True
            Me.SetSpeechRecognitionConfidenceThreshold()
            If Not Me.MenuOptionsSpeechRecognitionDisabled.Checked Then
                InitializeSpeechRecognition()
            End If
        Else
            Me.MenuOptionsSpeechRecognitionEnabled.Checked = My.Settings.SystemSpeechRecognitionThreshold < 1
            Me.MenuOptionsSpeechRecognitionEnabled.Enabled = False
            CancelSpeechRecognition()
        End If
    End Sub

    ''' <summary>
    '''  Handles the <see cref="CheckBox.CheckedChanged"/> event
    '''  for the <see cref="MenuOptionsAutoLogin"/> checkbox.
    '''  Updates the application's AutoLogin setting based on the checkbox state.
    ''' </summary>
    ''' <param name="sender">
    '''  The source of the event, a <see cref="CheckBox"/> control.
    ''' </param>
    ''' <param name="e">An <see cref="EventArgs"/> that contains the event data.</param>
    Private Sub MenuOptionsAutoLogin_CheckedChanged(sender As Object, e As EventArgs) _
        Handles MenuOptionsAutoLogin.CheckedChanged

        My.Settings.AutoLogin = Me.MenuOptionsAutoLogin.Checked
    End Sub

    ''' <summary>
    '''  Handles the <see cref="ToolStripMenuItem.Click"/> event
    '''  for the <see cref="MenuOptionsColorPicker"/> menu item.
    '''  Opens the <see cref="OptionsColorPickerDialog"/> for color selection.
    ''' </summary>
    ''' <param name="sender">
    '''  The source of the event, a <see cref="ToolStripMenuItem"/> control.
    ''' </param>
    ''' <param name="e">An <see cref="EventArgs"/> that contains the event data.</param>
    Private Sub MenuOptionsColorPicker_Click(sender As Object, e As EventArgs) _
        Handles MenuOptionsColorPicker.Click

        Using o As New OptionsColorPickerDialog()
            o.ShowDialog(owner:=Me)
        End Using
    End Sub

    ''' <summary>
    '''  Handles the <see cref="ToolStripMenuItem.Click"/> event
    '''  for the <see cref="MenuOptionsConfigureTiTR_Click"/> menu item.
    '''  Opens the <see cref="OptionsConfigureTiTR"/> for configuration of
    '''  Time in Tight Range (TiTR).
    ''' </summary>
    ''' <param name="sender">
    '''  The source of the event, a <see cref="ToolStripMenuItem"/> control.
    ''' </param>
    ''' <param name="e">An <see cref="EventArgs"/> that contains the event data.</param>
    Private Sub MenuOptionsConfigureTiTR_Click(sender As Object, e As EventArgs) _
        Handles MenuOptionsConfigureTiTR.Click

        Dim result As DialogResult = OptionsConfigureTiTR.ShowDialog(owner:=Me)
        If result = DialogResult.OK Then
            Me.MenuOptionsConfigureTiTR.Text = $"Configure TiTR ({OptionsConfigureTiTR.GetTiTrMsg()})..."
            Me.TiTRMgsLabel2.Text = OptionsConfigureTiTR.GetTiTrMsg()

            ' Update the TiTR compliance values based on the user's configuration.
            Me.UpdateTimeInRange()
        End If
    End Sub

    ''' <summary>
    '''  Handles the <see cref="ToolStripMenuItem.Click"/> event
    '''  for the <see cref="MenuOptionsEditPumpSettings"/> menu item.
    '''  Loads and deserializes the current user's pump settings from JSON.
    ''' </summary>
    ''' <param name="sender">
    '''  The source of the event, a <see cref="ToolStripMenuItem"/> control.
    ''' </param>
    ''' <param name="e">An <see cref="EventArgs"/> that contains the event data.</param>
    Private Sub MenuOptionsEditPumpSettings_Click(sender As Object, e As EventArgs) _
        Handles MenuOptionsEditPumpSettings.Click

        SetUpCareLinkUser(forceUI:=True)
        Dim element As JsonElement = ReadJsonElementFromFile(path:=GetUserSettingsPath())
        If Not element.IsEmpty Then
            Dim cur As CurrentUserRecord
            Try
                cur = element.FromJson(Of CurrentUserRecord)()
            Catch ex As JsonException
                cur = Nothing
            End Try
            CurrentUser = cur
        End If
    End Sub

    ''' <summary>
    '''  Handles the <see cref="ToolStripMenuItem.Click"/> event for
    '''  the <see cref="MenuOptionsFilterRawJSONData"/> menu item.
    '''  Toggles the filtering of raw JSON data in all <see cref="DataGridView"/> Controls
    '''  by hiding columns as defined by their respective helpers.
    ''' </summary>
    ''' <param name="sender">
    '''  The source of the event, a <see cref="ToolStripMenuItem"/> control.
    ''' </param>
    ''' <param name="e">An <see cref="EventArgs"/> that contains the event data.</param>
    Private Sub MenuOptionsFilterRawJSONData_Click(sender As Object, e As EventArgs) _
        Handles MenuOptionsFilterRawJSONData.Click

        HideDataGridViewColumnsByName(Of ActiveInsulin)(dgv:=Me.DgvActiveInsulin)
        HideDataGridViewColumnsByName(Of AutoBasalDelivery)(dgv:=Me.DgvAutoBasalDelivery)
        HideDataGridViewColumnsByName(Of AutoModeStatus)(dgv:=Me.DgvAutoModeStatus)
        HideDataGridViewColumnsByName(Of BannerState)(dgv:=Me.DgvPumpBannerState)
        HideDataGridViewColumnsByName(Of Basal)(dgv:=Me.DgvBasal)
        HideDataGridViewColumnsByName(Of BasalPerHour)(dgv:=Me.DgvBasalPerHour)
        HideDataGridViewColumnsByName(Of Calibration)(dgv:=Me.DgvCalibration)
        HideDataGridViewColumnsByName(Of CareLinkUserDataRecord)(dgv:=Me.DgvCareLinkUsers)
        HideDataGridViewColumnsByName(Of CurrentUserRecord)(dgv:=Me.DgvCurrentUser)
        HideDataGridViewColumnsByName(Of Insulin)(dgv:=Me.DgvInsulin)
        HideDataGridViewColumnsByName(Of LastAlarm)(dgv:=Me.DgvLastAlarm)
        HideDataGridViewColumnsByName(Of LastSG)(dgv:=Me.DgvLastSG)
        HideDataGridViewColumnsByName(Of Limit)(dgv:=Me.DgvLimits)
        HideDataGridViewColumnsByName(Of LowGlucoseSuspended)(dgv:=Me.DgvLowGlucoseSuspended)
        HideDataGridViewColumnsByName(Of Meal)(dgv:=Me.DgvMeal)
        HideDataGridViewColumnsByName(Of BgReading)(dgv:=Me.DgvBgReadings)
        HideDataGridViewColumnsByName(Of SG)(dgv:=Me.DgvSGs)
        HideDataGridViewColumnsByName(Of TherapyAlgorithmState)(dgv:=Me.DgvTherapyAlgorithmState)
        HideDataGridViewColumnsByName(Of TimeChange)(dgv:=Me.DgvTimeChange)
    End Sub

    ''' <summary>
    '''  Handles the <see cref="ToolStripMenuItem.Click"/> event
    '''  for the <see cref="MenuOptionsSpeechHelpShown"/> menu item.
    '''  Updates the <see cref="My.Settings.SystemSpeechHelpShown"/> setting
    '''  based on the menu item's checked state.
    ''' </summary>
    ''' <param name="sender">
    '''  The source of the event, a <see cref="ToolStripMenuItem"/> control.
    ''' </param>
    ''' <param name="e">An <see cref="EventArgs"/> that contains the event data.</param>
    Private Sub MenuOptionsSpeechHelpShown_Click(sender As Object, e As EventArgs) _
        Handles MenuOptionsSpeechHelpShown.Click

        My.Settings.SystemSpeechHelpShown = Me.MenuOptionsSpeechHelpShown.Checked
        My.Settings.Save()
    End Sub

    ''' <summary>
    '''  Handles the <see cref="ToolStripMenuItem.Click"/> event for
    '''  the <see cref="MenuOptionsSpeechRecognition80"/> menu item.
    '''  Sets the speech recognition confidence threshold to 0.8 and
    '''  updates the UI and speech recognition state.
    ''' </summary>
    ''' <param name="sender">
    '''  The source of the event, a <see cref="ToolStripMenuItem"/> control.
    ''' </param>
    ''' <param name="e">An <see cref="EventArgs"/> that contains the event data.</param>
    Private Sub MenuOptionsSpeechRecognition80_Click(sender As Object, e As EventArgs) _
        Handles MenuOptionsSpeechRecognition80.Click,
                MenuOptionsSpeechRecognition85.Click,
                MenuOptionsSpeechRecognition90.Click,
                MenuOptionsSpeechRecognition95.Click,
                MenuOptionsSpeechRecognitionDisabled.Click

        Dim menuItem As ToolStripMenuItem = CType(sender, ToolStripMenuItem)
        Select Case menuItem.Name
            Case "MenuOptionsSpeechRecognition80"
                My.Settings.SystemSpeechRecognitionThreshold = 0.8
            Case "MenuOptionsSpeechRecognition85"
                My.Settings.SystemSpeechRecognitionThreshold = 0.85
            Case "MenuOptionsSpeechRecognition90"
                My.Settings.SystemSpeechRecognitionThreshold = 0.9
            Case "MenuOptionsSpeechRecognition95"
                My.Settings.SystemSpeechRecognitionThreshold = 0.95
            Case "MenuOptionsSpeechRecognitionDisabled"
                My.Settings.SystemSpeechRecognitionThreshold = 1.0
        End Select

        My.Settings.Save()
        Me.SetSpeechRecognitionConfidenceThreshold()
        If Me.MenuOptionsSpeechRecognitionEnabled.Checked Then
            InitializeSpeechRecognition()
        Else
            CancelSpeechRecognition()
        End If
    End Sub

    ''' <summary>
    '''  Handles the <see cref="ToolStripMenuItem.Click"/> event for
    '''  the <see cref="MenuOptionsUseLocalTimeZone"/> menu item.
    '''  Sets the application's time zone to local or server based
    '''  on the menu item's checked state, and updates the
    '''  corresponding setting if changed.
    ''' </summary>
    ''' <param name="sender">
    '''  The source of the event, a <see cref="ToolStripMenuItem"/> control.
    ''' </param>
    ''' <param name="e">An <see cref="EventArgs"/> that contains the event data.</param>
    Private Sub MenuOptionsUseLocalTimeZone_Click(sender As Object, e As EventArgs) _
        Handles MenuOptionsUseLocalTimeZone.Click

        Dim saveRequired As Boolean = Me.MenuOptionsUseLocalTimeZone.Checked <> My.Settings.UseLocalTimeZone
        s_useLocalTimeZone = Me.MenuOptionsUseLocalTimeZone.Checked
        My.Settings.UseLocalTimeZone = s_useLocalTimeZone
        If s_useLocalTimeZone Then
            PumpTimeZoneInfo = TimeZoneInfo.Local
        ElseIf PatientData IsNot Nothing Then
            SetPatientTimeZone(owner:=Me, timeZoneName:=PatientData.ClientTimeZoneName)
        End If
        If saveRequired Then
            My.Settings.Save()
        End If
        If ProgramInitialized AndAlso PatientData IsNot Nothing Then
            Me.UpdateAllTabPages(fromFile:=Not _livePollingEnabled)
        End If
    End Sub

    Private Sub SelectPatientTimeZone_Click(sender As Object, e As EventArgs)
        If PatientData Is Nothing OrElse String.IsNullOrWhiteSpace(value:=PatientData.ClientTimeZoneName) Then
            MessageBox.Show(owner:=Me,
                            text:="No patient time-zone name is available.",
                            caption:="Patient time zone",
                            buttons:=MessageBoxButtons.OK,
                            icon:=MessageBoxIcon.Information)
            Return
        End If
        If SelectPatientTimeZone(owner:=Me, timeZoneName:=PatientData.ClientTimeZoneName) Then
            s_useLocalTimeZone = False
            My.Settings.UseLocalTimeZone = False
            Me.MenuOptionsUseLocalTimeZone.Checked = False
            My.Settings.Save()
            If ProgramInitialized Then
                Me.UpdateAllTabPages(fromFile:=Not _livePollingEnabled)
            End If
        End If
    End Sub

    ''' <summary>
    '''  Handles the <see cref="ToolStripMenuItem.Click"/> event for
    '''  the <see cref="MenuViewShowChartLegends"/> menu item.
    '''  Toggles the visibility of chart legends for all main charts and updates
    '''  the application settings.
    ''' </summary>
    ''' <param name="sender">
    '''  The source of the event, a <see cref="ToolStripMenuItem"/> control.
    ''' </param>
    ''' <param name="e">An <see cref="EventArgs"/> that contains the event data.</param>
    Private Sub MenuViewShowChartLegends_Click(sender As Object, e As EventArgs) _
        Handles MenuViewShowChartLegends.Click

        Dim showLegend As Boolean = Me.MenuViewShowChartLegends.Checked
        _activeInsulinChartLegend.Enabled = showLegend
        _summaryChartLegend.Enabled = showLegend
        _treatmentMarkersChartLegend.Enabled = showLegend
        My.Settings.SystemShowLegends = showLegend
        My.Settings.Save()
    End Sub

    ''' <summary>
    '''  Sets the checked state of speech recognition confidence threshold
    '''  menu items based on the current headerText in
    '''  <see cref="My.Settings.SystemSpeechRecognitionThreshold"/>.
    '''  Ensures only the selected threshold is checked.
    ''' </summary>
    Private Sub SetSpeechRecognitionConfidenceThreshold()
        Select Case My.Settings.SystemSpeechRecognitionThreshold
            Case 1
                Me.MenuOptionsSpeechRecognitionDisabled.Checked = True
                Me.MenuOptionsSpeechRecognition80.Checked = False
                Me.MenuOptionsSpeechRecognition85.Checked = False
                Me.MenuOptionsSpeechRecognition90.Checked = False
                Me.MenuOptionsSpeechRecognition95.Checked = False
            Case 0.8
                Me.MenuOptionsSpeechRecognitionDisabled.Checked = False
                Me.MenuOptionsSpeechRecognition80.Checked = True
                Me.MenuOptionsSpeechRecognition85.Checked = False
                Me.MenuOptionsSpeechRecognition90.Checked = False
                Me.MenuOptionsSpeechRecognition95.Checked = False
            Case 0.85
                Me.MenuOptionsSpeechRecognitionDisabled.Checked = False
                Me.MenuOptionsSpeechRecognition80.Checked = False
                Me.MenuOptionsSpeechRecognition85.Checked = True
                Me.MenuOptionsSpeechRecognition90.Checked = False
                Me.MenuOptionsSpeechRecognition95.Checked = False
            Case 0.9
                Me.MenuOptionsSpeechRecognitionDisabled.Checked = False
                Me.MenuOptionsSpeechRecognition80.Checked = False
                Me.MenuOptionsSpeechRecognition85.Checked = False
                Me.MenuOptionsSpeechRecognition90.Checked = True
                Me.MenuOptionsSpeechRecognition95.Checked = False
            Case 0.95
                Me.MenuOptionsSpeechRecognitionDisabled.Checked = False
                Me.MenuOptionsSpeechRecognition80.Checked = False
                Me.MenuOptionsSpeechRecognition85.Checked = False
                Me.MenuOptionsSpeechRecognition90.Checked = False
                Me.MenuOptionsSpeechRecognition95.Checked = True
        End Select
        Me.MenuOptionsSpeechRecognitionEnabled.Checked = Not Me.MenuOptionsSpeechRecognitionDisabled.Checked
    End Sub

#End Region ' Menus Options

#Region "View Menu Events"

    ''' <summary>
    '''  Handles the <see cref="ToolStripMenuItem.Click"/> event for
    '''  the <see cref="MenuShowMiniDisplay"/> menu item.
    '''  Hides the main form and displays the mini SmartGuard display window.
    ''' </summary>
    ''' <param name="sender">
    '''  The source of the event, a <see cref="ToolStripMenuItem"/> control.
    ''' </param>
    ''' <param name="e">An <see cref="EventArgs"/> that contains the event data.</param>
    Private Sub MenuShowMiniDisplay_Click(sender As Object, e As EventArgs) _
        Handles MenuShowMiniDisplay.Click

        Me.Hide()
        _sgMiniDisplay.Show()
    End Sub

#End Region ' View Menu Events

#Region "Help Menu Events"

    ''' <summary>
    '''  Handles the <see cref="ToolStripMenuItem.Click"/> event for
    '''  the <see cref="MenuHelpAbout"/> menu item.
    '''  Displays the About dialog box for the application.
    ''' </summary>
    ''' <param name="sender">
    '''  The source of the event, a <see cref="ToolStripMenuItem"/> control.
    ''' </param>
    ''' <param name="e">An <see cref="EventArgs"/> that contains the event data.</param>
    Private Sub MenuHelpAbout_Click(sender As Object, e As EventArgs) _
        Handles MenuHelpAbout.Click

        AboutBox1.ShowDialog(owner:=Me)
    End Sub

    ''' <summary>
    '''  Handles the <see cref="ToolStripMenuItem.Click"/> event
    '''  for the <see cref="MenuHelpCheckForUpdates"/> menu item.
    '''  Initiates an asynchronous check for application updates and reports the result.
    ''' </summary>
    ''' <param name="sender">
    '''  The source of the event, a <see cref="ToolStripMenuItem"/> control.
    ''' </param>
    ''' <param name="e">An <see cref="EventArgs"/> that contains the event data.</param>
    Private Sub MenuHelpCheckForUpdates_Click(sender As Object, e As EventArgs) Handles MenuHelpCheckForUpdates.Click
        CheckForUpdatesAsync(reportSuccessfulResult:=True)
    End Sub

    ''' <summary>
    '''  Handles the <see cref="ToolStripMenuItem.Click"/> event for the
    '''  <see cref="MenuHelpReportAnIssue"/> menu item.
    '''  Opens the GitHub issues page for the CareLink™ project in the default web browser.
    ''' </summary>
    ''' <param name="sender">
    '''  The source of the event, a <see cref="ToolStripMenuItem"/> control.
    ''' </param>
    ''' <param name="e">An <see cref="EventArgs"/> that contains the event data.</param>
    Private Sub MenuHelpReportAnIssue_Click(sender As Object, e As EventArgs) Handles MenuHelpReportAnIssue.Click
        OpenUrlInBrowser(url:=$"{GitHubCareLinkUrl}issues")
    End Sub

    ''' <summary>
    '''  Handles the <see cref="ToolStripMenuItem.Click"/> event for
    '''  the <see cref="MenuHelpShowControlPositions"/> menu item.
    '''  This event is raised when the Show Control Positions menu item is clicked.
    ''' </summary>
    ''' <param name="sender">The source of the event, a <see cref="ToolStripMenuItem"/> control.</param>
    ''' <param name="e">An <see cref="EventArgs"/> that contains the event data.</param>
    Private Sub MenuHelpShowControlPositions_Click(sender As Object, e As EventArgs) _
        Handles MenuHelpShowControlPositions.Click
        Me.ShowControlPositions()
    End Sub

    Private Sub MenuHelpShowLogger_Click(sender As Object, e As EventArgs) Handles MenuViewShowLogger.Click
        If s_showLogger Then
            s_showLogger = False
            Me.MenuViewShowLogger.Checked = False
            LoggerForm.Hide()
        Else
            s_showLogger = True
            Me.MenuViewShowLogger.Checked = True
            InitLogger(show:=True)
        End If
    End Sub

#End Region ' Help Menu Events

#End Region 'Form1 Menu Events

#Region "Form Misc Events"

    ''' <summary>
    '''  Handles the <see cref="Label.Paint"/> event
    '''  for the <see cref="ActiveInsulinValue"/> control.
    '''  Draws a solid lime green border around the ActiveInsulinValue label.
    ''' </summary>
    ''' <param name="sender">The source of the event, the ActiveInsulinValue label.</param>
    ''' <param name="e">A <see cref="PaintEventArgs"/> that contains the event data.</param>
    Private Sub ActiveInsulinValue_Paint(sender As Object, e As PaintEventArgs) Handles ActiveInsulinValue.Paint
        ControlPaint.DrawBorder(e.Graphics,
                                bounds:=e.ClipRectangle,
                                leftColor:=Color.LimeGreen,
                                leftWidth:=3,
                                leftStyle:=ButtonBorderStyle.Solid,
                                topColor:=Color.LimeGreen,
                                topWidth:=3,
                                topStyle:=ButtonBorderStyle.Solid,
                                rightColor:=Color.LimeGreen,
                                rightWidth:=3,
                                rightStyle:=ButtonBorderStyle.Solid,
                                bottomColor:=Color.LimeGreen,
                                bottomWidth:=3,
                                bottomStyle:=ButtonBorderStyle.Solid)
    End Sub

    Private Sub SensorTimeLeftLabel_TextChanged(sender As Object, e As EventArgs) _
        Handles SensorTimeLeftLabel.TextChanged, SensorTimeLeftLabel.SizeChanged

        Dim label As Label = Me.SensorTimeLeftLabel
        If String.IsNullOrWhiteSpace(value:=label.Text) OrElse label.ClientSize.IsEmpty Then Return

        Dim available As Size = label.ClientSize
        Dim flags As TextFormatFlags = TextFormatFlags.NoPadding Or TextFormatFlags.WordBreak
        Dim bestSize As Single = SensorTimeLeftMinFontSize
        Dim size As Single = SensorTimeLeftMaxFontSize

        While size >= SensorTimeLeftMinFontSize
            Using testFont As New Font(family:=label.Font.FontFamily,
                                       emSize:=size,
                                       label.Font.Style)
                Dim measured As Size =
                TextRenderer.MeasureText(label.Text,
                                         font:=testFont,
                                         proposedSize:=New Size(available.Width, height:=Integer.MaxValue),
                                         flags)
                If measured.Width <= available.Width AndAlso measured.Height <= available.Height Then
                    bestSize = size
                    Exit While
                End If
            End Using
            size -= 0.5F
        End While

        If Math.Abs(value:=label.Font.Size - bestSize) > 0.01F Then
            Dim oldFont As Font = label.Font
            label.Font = New Font(family:=oldFont.FontFamily, emSize:=bestSize, oldFont.Style)
            oldFont.Dispose()
        End If
    End Sub

    ''' <summary>
    '''  Handles the <see cref="CheckBox.CheckedChanged"/> event for
    '''  the <see cref="UseAdvanceAITDecayCheckBox"/>.
    '''  Updates the checkbox text and the
    '''  <see cref="CurrentUser.UseAdvancedAitDecay"/> property, then updates
    '''  the active insulin chart.
    ''' </summary>
    ''' <param name="sender">
    '''  The source of the event, a <see cref="CheckBox"/> control.
    ''' </param>
    ''' <param name="e">An <see cref="EventArgs"/> that contains the event data.</param>
    Private Sub TemporaryUseAdvanceAITDecayCheckBox_CheckedChanged(sender As Object, e As EventArgs) _
        Handles UseAdvanceAITDecayCheckBox.CheckedChanged

        If CurrentUser Is Nothing Then
            Exit Sub
        End If

        ' Update the checkbox text based on the current state and insulin type.
        With CurrentUser
            Dim checkState As CheckState =
                Me.UseAdvanceAITDecayCheckBox.CheckState
            Dim whileUsing As String =
                $" hours, while using { .InsulinTypeName}"
            Me.UseAdvanceAITDecayCheckBox.Text =
                If(checkState = CheckState.Checked,
                   $"Advanced Decay, AIT will decay over { .InsulinRealAit}{ whileUsing}",
                   $"AIT will decay over { .PumpAit.ToHoursMinutes}{ whileUsing}")

            CurrentUser.UseAdvancedAitDecay = checkState
        End With
        If _remainingInsulinList.Count = 0 Then Exit Sub
        Me.UpdateActiveInsulinChart()
    End Sub

#End Region ' Form Misc Events

#Region "NotifyIcon Events"

    ''' <summary>
    '''  Handles the <see cref="NotifyIcon.DoubleClick"/> event
    '''  for the application's notification icon. Restores the main window
    '''  to the taskbar and sets its state to normal when the icon is double-clicked.
    ''' </summary>
    ''' <param name="sender">
    '''  The source of the event, a <see cref="NotifyIcon"/> control.
    ''' </param>
    ''' <param name="e">An <see cref="EventArgs"/> that contains the event data.</param>
    Private Sub NotifyIcon1_DoubleClick(sender As Object, e As EventArgs) Handles NotifyIcon1.DoubleClick

        Me.ShowInTaskbar = True
        Me.WindowState = FormWindowState.Normal
    End Sub

#End Region ' NotifyIcon Events

#Region "Settings Events"

    ''' <summary>
    '''  Handles the <see cref="ApplicationSettingsBase.SettingChanging"/> event
    '''  for application settings.
    '''  This method is called whenever a setting is about to change,
    '''  except for settings whose names start with "System".
    '''  It checks if the new headerText is different from the current headerText (case-insensitive).
    '''  If the setting being changed is "CareLinkUserName", it updates the logged-on user
    '''  in <see cref="LoginHelpers.LoginDialog"/>.
    '''  If the user does not exist in <see cref="s_allUserSettingsData"/>,
    '''  a new <see cref="CareLinkUserDataRecord"/> is created and added.
    '''  Finally, all user records are saved with the updated headerText.
    ''' </summary>
    ''' <param name="sender">The source of the event, typically the settings object.</param>
    ''' <param name="e">
    '''  A <see cref="SettingChangingEventArgs"/> containing the event data,
    '''  including the setting name and new headerText.
    ''' </param>
    Private Sub MySettings_SettingChanging(sender As Object, e As SettingChangingEventArgs)
        If e.SettingName.StartsWithNoCase(value:="System") Then Exit Sub

        Dim value As String = Convert.ToString(value:=e.NewValue)
        Dim settingName As String =
            Convert.ToString(value:=My.Settings(propertyName:=e.SettingName))

        If String.Equals(a:=settingName, b:=value, ComparisonType) Then
            Exit Sub
        End If

        If e.SettingName = "CareLinkUserName" Then
            If s_allUserSettingsData?.ContainsKey(key:=value) Then
                LoginHelpers.LoginDialog.LoggedOnUser = s_allUserSettingsData(itemName:=value)
                Exit Sub
            End If
            Dim userSettings As New CareLinkUserDataRecord(parent:=s_allUserSettingsData)
            userSettings.UpdateValue(key:=e.SettingName, value)
            s_allUserSettingsData.Add(value:=userSettings)
        End If
        If LoginHelpers.LoginDialog.LoggedOnUser IsNot Nothing Then
            s_allUserSettingsData.SaveAllUserRecords(LoginHelpers.LoginDialog.LoggedOnUser, key:=e.SettingName, value)
        End If
    End Sub

#End Region ' Settings Events

#Region "Summary Events"

    ''' <summary>
    '''  Handles the <see cref="MouseHover"/> event for the CalibrationDueImage control.
    '''  Displays a tooltip with the time of the next calibration if it is
    '''  due within the next 24 hours.
    ''' </summary>
    ''' <param name="sender">
    '''  The source of the event, typically the CalibrationDueImage control.
    ''' </param>
    ''' <param name="e">An <see cref="EventArgs"/> that contains the event data.</param>
    Private Sub CalibrationDueImage_MouseHover(sender As Object, e As EventArgs) _
        Handles CalibrationDueImage.MouseHover

        If CInt(TimeToNextCalibrationMinutes).IsBetweenExclusive(lowerBound:=0, upperBound:=1440) Then
            Dim due As String = LocalPumpTime.AddMinutes(value:=TimeToNextCalibrationMinutes).ToShortTimeString()
            Dim caption As String = $"Calibration Due {due}"
            _calibrationToolTip.SetToolTip(control:=Me.CalibrationDueImage, caption)
        End If
    End Sub

    ''' <summary>
    '''  Handles the <see cref="MouseHover"/> event for the SensorDaysLeftLabel control.
    '''  Displays a tooltip with the remaining sensor duration in hours
    '''  if it is less than 24 hours.
    ''' </summary>
    ''' <param name="sender">
    '''  The source of the event.
    ''' </param>
    ''' <param name="e">An <see cref="EventArgs"/> that contains the event data.</param>
    Private Sub Last24HrCarbLabel_MouseHover(sender As Object, e As EventArgs) Handles _
        Last24HrCarbsLabel.MouseHover,
        Last24HrCarbsValueLabel.MouseHover

        If s_totalCarbs = 0 Then
            Exit Sub
        End If
        Dim caption As String = $"Carb Ratio {CDbl(s_totalCarbs / s_totalManualBolus):N1}"
        _carbRatio.SetToolTip(control:=DirectCast(sender, Label), caption)
    End Sub

    Private Sub PositionSensorDaysLabel()
        Dim size As Size = Me.SensorTimeLeftPictureBox.ClientSize
        Me.SensorDaysLeftLabel.SetBounds(x:=CInt(size.Width * 0.06),
                                         y:=CInt(size.Height * 0.27),
                                         width:=CInt(size.Width * 0.7),
                                         height:=CInt(size.Height * 0.5))
    End Sub

    Private Sub SensorTimeLeftPictureBox_Resize(sender As Object, e As EventArgs) _
        Handles SensorTimeLeftPictureBox.Resize

        If Me.SensorDaysLeftLabel IsNot Nothing AndAlso
           Me.SensorDaysLeftLabel.Parent Is Me.SensorTimeLeftPictureBox Then
            Me.PositionSensorDaysLabel()
        End If
    End Sub

#End Region ' Summary Events

#Region "Tab Events"

    ''' <summary>
    '''  Handles the <see cref="TabControl.Selecting"/> event for the main tab control.
    '''  Updates the cursor and last selected tab index based on the selected tab page.
    ''' </summary>
    ''' <param name="sender">The source of the event, typically a TabControl control.</param>
    ''' <param name="e">
    '''  A <see cref="TabControlCancelEventArgs"/> that contains the event data.
    ''' </param>
    ''' <remarks>
    '''  This method is used to manage cursor visibility and
    '''  last selected tab index for navigation.
    ''' </remarks>
    Private Sub TabControlPage1_Selecting(sender As Object, e As TabControlCancelEventArgs) _
        Handles TabControlPage1.Selecting

        Select Case e.TabPage.Name
            Case NameOf(TabPage15More)
                Me.DgvCareLinkUsers.InitializeDgv()
                For Each c As DataGridViewColumn In Me.DgvCareLinkUsers.Columns
                    c.Visible = Not HideColumn(Of CareLinkUserDataRecord)(c.DataPropertyName)
                Next
                Me.TabControlPage2.SelectedIndex =
                    If(_lastMarkerTabLocation.Page = 0,
                       0,
                       _lastMarkerTabLocation.Tab)
                Me.TabControlPage1.Visible = False
                Exit Sub
            Case NameOf(TabPage13SensorGlucose), NameOf(TabPage11NotificationsCleared)
                If Not _updating AndAlso Me.TabControlPage1.Visible AndAlso Me.IsHandleCreated Then
                    Me.CursorStarted(pumpMessages:=False)
                    Try
                        Me.BeginInvoke(method:=New Action(Sub()
                                                              Me.CursorFinished(pumpMessages:=False)
                                                          End Sub))
                    Catch
                        Me.CursorFinished(pumpMessages:=False)
                        Throw
                    End Try
                End If
        End Select
        _lastSummaryTabIndex = e.TabPageIndex
    End Sub

    ''' <summary>
    '''  Handles the <see cref="TabControlPage2.Selecting"/> event for the
    '''  secondary tab control. Updates the selected index and
    '''  visibility of the main tab control based on the selected tab page.
    ''' </summary>
    ''' <param name="sender">The source of the event, typically a TabControl control.</param>
    ''' <param name="e">
    '''  A <see cref="TabControlCancelEventArgs"/> that contains the event data.
    ''' </param>
    ''' <remarks>
    '''  This method is used to manage navigation between different summary tabs
    '''  and user settings.
    ''' </remarks>
    Private Sub TabControlPage2_Selecting(sender As Object, e As TabControlCancelEventArgs) _
        Handles TabControlPage2.Selecting

        Select Case e.TabPage.Name
            Case NameOf(TabPage12BackToHomePage)
                Me.TabControlPage1.SelectedIndex = _lastSummaryTabIndex
                Me.TabControlPage1.Visible = True
                Exit Sub
            Case NameOf(TabPage11AllUsers)
                If s_allUserSettingsData Is Nothing Then
                    Me.DgvCareLinkUsers.DataSource = Nothing
                Else
                    ' Convert non-generic collection to a List(Of CareLinkUserDataRecord)
                    Me.DgvCareLinkUsers.BindToList(items:=s_allUserSettingsData.Cast(Of CareLinkUserDataRecord)() _
                                                                               .ToList())
                End If
                For Each c As DataGridViewColumn In Me.DgvCareLinkUsers.Columns
                    c.Visible = Not HideColumn(Of CareLinkUserDataRecord)(item:=c.DataPropertyName)
                Next
            Case Else
                Const tabPageName As String = NameOf(TabPage09BasalPerHour)
                If e.TabPageIndex <= GetTabIndexFromName(tabPageName) Then
                    _lastMarkerTabLocation = (Page:=1, Tab:=e.TabPageIndex)
                End If
        End Select
    End Sub

#End Region ' Tab Events

#Region "TableLayoutPanelTop Button Events"

    ''' <summary>
    '''  Handles the <see cref="Button.Click"/> event for buttons
    '''  in the top TableLayoutPanel controls.
    '''  This method is used to navigate to the corresponding
    '''  summary tab based on the button clicked.
    ''' </summary>
    ''' <param name="sender">The source of the event, typically a Button control.</param>
    ''' <param name="e">An <see cref="EventArgs"/> that contains the event data.</param>
    ''' <remarks>
    '''  The method identifies the tab name from the button's parent TableLayoutPanel and
    '''  selects the appropriate tab in the main tab control.
    ''' </remarks>
    Private Sub TableLayoutPanelTopButton_Click(sender As Object, e As EventArgs) Handles _
        TlpActiveInsulinTop.ButtonClick,
        TlpAutoBasalDeliveryTop.ButtonClick,
        TlpAutoModeStatusTop.ButtonClick,
        TlpPumpBannerStateTop.ButtonClick,
        TlpBasalTop.ButtonClick,
        TlpBgReadingsTop.ButtonClick,
        TlpCalibrationTop.ButtonClick,
        TlpInsulinTop.ButtonClick,
        TlpLastAlarmTop.ButtonClick,
        TlpLastSgTop.ButtonClick,
        TlpLimitsTop.ButtonClick,
        TlpLowGlucoseSuspendedTop.ButtonClick,
        TlpMealTop.ButtonClick,
        TlpNotificationActiveTop.ButtonClick,
        TlpNotificationsClearedTop.ButtonClick,
        TlpSgsTop.ButtonClick,
        TlpTherapyAlgorithmStateTop.ButtonClick,
        TlpTimeChangeTop.ButtonClick

        Me.TabControlPage1.Visible = True
        Dim button As Button = CType(sender, Button)
        Dim panelTop As TableLayoutPanelTopEx = CType(button.Parent, TableLayoutPanelTopEx)
        Dim tabName As String = panelTop.LabelText.Split(separator:=":")(0).Remove(s:=" ")
        If tabName.Contains(value:="Marker") Then
            tabName = "Markers"
        ElseIf tabName = "NotificationHistory" Then
            tabName = If(panelTop.Name.Contains(value:="Active"),
                         NameOf(ActiveNotification),
                         NameOf(ClearedNotifications))

        ElseIf tabName = "LastSensorGlucose" Then
            tabName = "LastSG"
        ElseIf tabName = "SensorGlucoseValues" Then
            tabName = "Sgs"
        End If
        Dim dgv As DataGridView = CType(Me.TabControlPage1.TabPages(index:=3).Controls(index:=0), DataGridView)
        For index As Integer = 0 To dgv.RowCount - 1
            Dim row As DataGridViewRow = dgv.Rows(index)
            Dim message As String = row.Cells(index:=1).FormattedValue.ToString
            Debug.WriteLine(message)
            If message.EqualsNoCase(b:=tabName) Then
                Me.TabControlPage1.SelectedIndex = 3
                dgv.CurrentCell = dgv.Rows(index).Cells(index:=2)
                s_currentSummaryRow = index
                Exit Sub
            End If
        Next
    End Sub

#End Region ' TableLayoutPanelTop Button Events

#Region "Timer Events"

    ''' <summary>
    '''  Handles the <see cref="Timer.Tick"/> event for the cursor timer.
    '''  This method is called periodically to reset the cursor position
    '''  if the chart is not zoomed.
    ''' </summary>
    ''' <param name="sender">The source of the event, typically a Timer control.</param>
    ''' <param name="e">An <see cref="EventArgs"/> that contains the event data.</param>
    ''' <remarks>
    '''  The timer is stopped if the chart is not zoomed,
    '''  and the cursor position is set to NaN.
    ''' </remarks>
    Private Sub CursorTimer_Tick(sender As Object, e As EventArgs) Handles CursorTimer.Tick
        If Not Me.SummaryChart.ChartAreas(name:=NameOf(ChartArea)).AxisX.ScaleView.IsZoomed Then
            Me.CursorTimer.Enabled = False
            Me.SummaryChart.ChartAreas(name:=NameOf(ChartArea)).CursorX.Position = Double.NaN
        End If
    End Sub

    ''' <summary>
    '''  Handles the <see cref="PowerModeChanged"/> event for system power mode changes.
    '''  This method is called when the system enters or resumes from a sleep state.
    '''  It manages the server update timer and updates the last update time accordingly.
    ''' </summary>
    ''' <param name="sender">
    '''  The source of the event, typically the application or system.
    ''' </param>
    ''' <param name="e">
    '''  A <see cref="PowerModeChangedEventArgs"/> that contains the event data.
    ''' </param>
    ''' <remarks>
    '''  The method stops the server update timer on suspend and restarts it on resume.
    ''' </remarks>
    Private Sub PowerModeChanged(sender As Object, e As PowerModeChangedEventArgs)
        Debug.WriteLine(message:=$"PowerModeChange {e.Mode}")
        Select Case e.Mode
            Case PowerModes.Suspend
                SetServerUpdateTimer(Start:=False)
                s_shuttingDown = True
                Me.SetLastUpdateTime(msg:="System Sleeping", highLight:=True)
            Case PowerModes.Resume
                Me.SetLastUpdateTime(msg:="System Awake", highLight:=True)
                s_shuttingDown = False
                Dim interval As Integer =
                    If(_livePollingEnabled,
                       LivePollingSchedule.MinimumPollMs,
                       ThirtySecondsInMilliseconds)
                SetServerUpdateTimer(Start:=True, interval)
        End Select

    End Sub

    ''' <summary>
    '''  Handles the <see cref="Timer.Tick"/> event for the server update timer.
    '''  This method is called periodically to update the server data and refresh the UI.
    ''' </summary>
    ''' <param name="sender">The source of the event, typically a Timer control.</param>
    ''' <param name="e">
    '''  An <see cref="EventArgs"/> that contains the event data.
    ''' </param>
    ''' <remarks>
    '''  The method checks if updates are in progress, retrieves recent data,
    '''  and updates the UI accordingly.
    ''' </remarks>
    Private Async Sub ServerUpdateTimer_Tick(sender As Object, e As EventArgs) Handles ServerUpdateTimer.Tick
        SetServerUpdateTimer(Start:=False)
        Dim lastErrorMessage As String = String.Empty

        ' Prevent concurrent updates without holding the lock across awaits
        SyncLock _updatingLock
            If _updating Then
                Debugger.Break()
                Return
            End If
            _updating = True
        End SyncLock

        Try
            ' Retrieve recent data asynchronously
            lastErrorMessage =
                If(Client IsNot Nothing,
                   Await Client.GetRecentDataAsync(retryTransientErrors:=False),
                   String.Empty)

            If IsPatientDataEmpty() Then
                If Client Is Nothing OrElse Not String.IsNullOrWhiteSpace(value:=lastErrorMessage) Then
                    Do
                        LoginDialog.LoginSourceAutomatic = FileToLoadOptions.Login
                        If LoginDialog.Visible Then
                            LoginDialog.Visible = False
                        End If
                        Dim result As DialogResult = Await LoginDialog.ShowDialogAsync(owner:=Me)
                        Select Case result
                            Case DialogResult.OK
                                _livePolling.Reset()
                                _livePollingEnabled = True
                                Exit Do
                            Case DialogResult.Cancel
                                SetServerUpdateTimer(Start:=False)
                                Return
                            Case DialogResult.Retry
                                Exit Do
                        End Select
                    Loop
                    lastErrorMessage = Await Client.GetRecentDataAsync()
                End If
            End If

            If _livePollingEnabled AndAlso
               String.IsNullOrEmpty(value:=lastErrorMessage) AndAlso
               Not IsPatientDataEmpty() Then

                _livePolling.Observe(data:=PatientData, observationTicks:=Stopwatch.GetTimestamp())
            End If
            Me.LoginStatus.ReportLoginStatus(hasErrors:=IsPatientDataEmpty(),
                                             lastErrorMessage)

            ' Server update finished; cursor unrelated to DataGridView bindings may be cleared.
            Me.SetOwnerCursor(newCursor:=Cursors.Default,
                              pumpMessages:=True)
        Finally
            SyncLock _updatingLock
                _updating = False
            End SyncLock
        End Try

        Dim sgString As String = "---"
        If Not IsPatientDataEmpty() Then
            s_useLocalTimeZone = My.Settings.UseLocalTimeZone
            Me.MenuOptionsUseLocalTimeZone.Checked = s_useLocalTimeZone
            If s_useLocalTimeZone Then
                PumpTimeZoneInfo = TimeZoneInfo.Local
            Else
                SetPatientTimeZone(owner:=Me, timeZoneName:=PatientData.ClientTimeZoneName)
            End If
            If PatientData.LastMedicalDeviceDataUpdateServerTime = PreviousMedicalDeviceDataUpdateServerTime AndAlso
               String.Equals(a:=_displayedTimeZoneId, b:=PumpTimeZoneInfo.Id,
                             comparisonType:=StringComparison.OrdinalIgnoreCase) Then
                Dim epochAsLocalDate As Date =
                    PatientData.LastMedicalDeviceDataUpdateServerTime.ToString.FromUnixTime.ToLocalTime

                ' The pump updates the lastMedicalDeviceDataUpdateServerEpoch headerText when
                ' it receives new data from the pump, but it may take a few minutes for the pump to receive
                ' and process the new data.
                ' If the epoch time is older than 6 minutes, it's likely that the pump has not yet updated
                ' with the new data, so we should highlight the last update time
                ' and show NaN for the SG headerText on the mini display.
                ' If it's within 6 minutes, we can assume that the pump has updated and
                ' we can show the actual SG headerText.
                If epochAsLocalDate.IsDateOlderThan(referenceDate:=Date.Now, span:=SixMinuteSpan) Then
                    Me.SetLastUpdateTime(highLight:=True,
                                         isDaylightSavingTime:=PumpTimeZoneInfo.IsDaylightSavingTime(epochAsLocalDate))
                    _sgMiniDisplay.SetCurrentSgString(sgString, f:=Single.NaN)
                Else
                    Me.SetLastUpdateTime(isDaylightSavingTime:=PumpTimeZoneInfo.IsDaylightSavingTime(epochAsLocalDate))
                    If PatientData.LastSG IsNot Nothing Then
                        sgString = PatientData.LastSG.ToNativeString()
                    End If
                    _sgMiniDisplay.SetCurrentSgString(sgString, f:=PatientData.LastSG.Sg)
                End If
            Else
                Me.UpdateAllTabPages(fromFile:=False)
            End If
        Else
            Me.LoginStatus.ReportLoginStatus(hasErrors:=True,
                                             lastErrorMessage)
            _sgMiniDisplay.SetCurrentSgString(sgString, f:=0)
        End If
        Dim nextInterval As Integer =
            If(_livePollingEnabled AndAlso
               String.IsNullOrEmpty(value:=lastErrorMessage) AndAlso
               Not IsPatientDataEmpty(),
                _livePolling.NextInterval(nowTicks:=Stopwatch.GetTimestamp()),
                RefreshRate1Min)
        SetServerUpdateTimer(Start:=True, interval:=nextInterval)
    End Sub

#End Region ' Timer Events

#End Region ' Events

#Region "Initialize Charts"

#Region "Initialize Summary Charts"

    ''' <summary>
    '''  Initializes the charts or rebuilds them when their configuration changes.
    ''' </summary>
    ''' <param name="forceRebuild">Whether to rebuild the charts even when their configuration is unchanged.</param>
    Friend Sub EnsureChartConfiguration(forceRebuild As Boolean)
        Dim predicate As Func(Of KeyValuePair(Of String, KnownColor), Boolean) =
            Function(entry As KeyValuePair(Of String, KnownColor)) As Boolean
                Return Not _chartColors.ContainsKey(entry.Key) OrElse
                        _chartColors(entry.Key) <> entry.Value
            End Function

        Dim colorsChanged As Boolean =
            GraphColorDictionary.Any(predicate)

        If Me.SummaryChart Is Nothing OrElse
           forceRebuild OrElse
           _chartNativeMmolL <> NativeMmolL OrElse
           colorsChanged Then

            Me.InitializeSummaryTabCharts()
            Me.InitializeActiveInsulinTabChart()
            Me.InitializeTreatmentMarkersChart()
            _chartNativeMmolL = NativeMmolL
            _chartColors = New Dictionary(Of String, KnownColor)(dictionary:=GraphColorDictionary,
                                                                 Comparer)
        End If
    End Sub

    ''' <summary>
    '''  Initializes the summary tab charts, including setting up
    '''  chart areas, series, and legends.
    '''  This method is called to prepare the summary chart for displaying
    '''  data related to insulin therapy.
    ''' </summary>
    Friend Sub InitializeSummaryTabCharts()
        Me.SummaryChart?.Dispose()
        Me.SplitContainer3.Panel1.Controls.Clear()
        Me.SummaryChart = CreateChart(key:=NameOf(SummaryChart))
        Dim summaryTitle As Title =
            CreateTitle(chartTitle:="Summary",
                        name:=NameOf(summaryTitle),
                        foreColor:=Me.SummaryChart.BackColor.ContrastingColor())

        Dim summaryChartArea As ChartArea = CreateChartArea(containingChart:=Me.SummaryChart)
        Me.SummaryChart.ChartAreas.Add(item:=summaryChartArea)
        _summaryChartLegend = CreateChartLegend(legendName:=NameOf(_summaryChartLegend))

        Me.SummaryAutoCorrectionSeries =
            CreateSeriesBasal(name:=AutoCorrectionSeriesName,
                              basalLegend:=_summaryChartLegend,
                              legendText:="Auto Correction",
                              yAxisType:=AxisType.Secondary)
        Me.SummaryBasalSeries =
            CreateSeriesBasal(name:=BasalSeriesName,
                              basalLegend:=_summaryChartLegend,
                              legendText:="Basal Series",
                              yAxisType:=AxisType.Secondary)
        Me.SummaryMinBasalSeries = CreateSeriesBasal(
            name:=MinBasalSeriesName,
            basalLegend:=_summaryChartLegend,
            legendText:="Min Basal",
            yAxisType:=AxisType.Secondary)
        Me.SummaryHighLimitSeries =
            CreateSeriesLimitsAndTarget(limitsLegend:=_summaryChartLegend,
                                        seriesName:=HighLimitSeriesName)
        Me.SummaryHighTiTRSeries =
            CreateSeriesLimitsAndTarget(limitsLegend:=_summaryChartLegend,
                                        seriesName:=HighTiTRSeriesName)
        Me.SummarySuspendSeries =
            CreateSeriesSuspend(basalLegend:=_summaryChartLegend)
        Me.SummaryTempTargetSeries =
            CreateSeriesTempTarget(tempLegend:=_summaryChartLegend)
        Me.SummaryTargetSgSeries =
            CreateSeriesLimitsAndTarget(limitsLegend:=_summaryChartLegend,
                                        seriesName:=TargetSgSeriesName)
        Me.SummarySgSeries =
            CreateSeriesSg(sgLegend:=_summaryChartLegend)
        Me.SummaryLowLimitSeries =
            CreateSeriesLimitsAndTarget(limitsLegend:=_summaryChartLegend,
                                        seriesName:=LowLimitSeriesName)
        Me.SummaryMarkerSeries =
            CreateSeriesWithoutVisibleLegend(YAxisType:=AxisType.Secondary)
        Me.SummaryTimeChangeSeries =
            CreateSeriesTimeChange(basalLegend:=_summaryChartLegend)

        With Me.SummaryChart
            With .Series
                .Add(item:=Me.SummarySuspendSeries)
                .Add(item:=Me.SummaryTempTargetSeries)
                .Add(item:=Me.SummaryHighLimitSeries)
                .Add(item:=Me.SummaryHighTiTRSeries)
                .Add(item:=Me.SummaryTargetSgSeries)
                .Add(item:=Me.SummaryLowLimitSeries)
                .Add(item:=Me.SummaryTimeChangeSeries)

                .Add(item:=Me.SummaryAutoCorrectionSeries)
                .Add(item:=Me.SummaryBasalSeries)
                .Add(item:=Me.SummaryMinBasalSeries)

                .Add(item:=Me.SummarySgSeries)
                .Add(item:=Me.SummaryMarkerSeries)

            End With
            With .Series(name:=SgSeriesName).EmptyPointStyle
                .BorderWidth = 4
                .Color = Color.Transparent
            End With
            .Legends.Add(item:=_summaryChartLegend)
            .Titles.Add(item:=summaryTitle)
        End With
        Me.SplitContainer3.Panel1.Controls.Add(value:=Me.SummaryChart)
    End Sub

    ''' <summary>
    '''  Initializes the Time in Range area of the home tab,
    '''  setting up labels and a chart for displaying time in range data.
    '''  This method is called to prepare the Time in Range chart and
    '''  labels for displaying compliance information.
    ''' </summary>
    Friend Sub InitializeTimeInRangeArea()
        Dim c As Control =
            Me.SplitContainer3.Panel2.Controls.FindControlByName(controlName:=NameOf(Me.TimeInRangeChart))
        If c Is Nothing Then
            Dim size As Integer = Me.SplitContainer3.Panel2.Width - 94
            Me.TimeInRangeChart = New Chart With {
                .Anchor = AnchorStyles.Top,
                .BackColor = Color.Transparent,
                .BackGradientStyle = GradientStyle.None,
                .BackSecondaryColor = Color.Transparent,
                .BorderlineColor = Color.Transparent,
                .BorderlineWidth = 0,
                .Size = New Size(width:=size, height:=size)}

            With Me.TimeInRangeChart
                .BorderSkin.BackSecondaryColor = Color.Transparent
                .BorderSkin.SkinStyle = BorderSkinStyle.None
                Dim timeInRangeChartArea As New ChartArea With {
                    .Name = NameOf(timeInRangeChartArea),
                    .BackColor = Color.Black}
                .ChartAreas.Add(item:=timeInRangeChartArea)
                Dim chartLabel As Label = Me.TirChartLabel
                Dim x As Integer = chartLabel.FindHorizontalMidpoint - (.Width \ 2)
                Dim y As Integer = CInt(chartLabel.FindVerticalMidpoint() - Math.Round(a:= .Height / 2.5))
                .Location = New Point(x, y)
                .Name = NameOf(TimeInRangeChart)
                Me.TimeInRangeSeries = New Series(name:=NameOf(TimeInRangeSeries)) With {
                    .ChartArea = NameOf(timeInRangeChartArea),
                    .ChartType = SeriesChartType.Doughnut}
                .Series.Add(item:=Me.TimeInRangeSeries)
                .Series(name:=NameOf(TimeInRangeSeries))(name:="DoughnutRadius") = "17"
            End With
            Me.SplitContainer3.Panel2.Controls.Add(value:=Me.TimeInRangeChart)
        End If
        Me.PositionControlsInPanel()
    End Sub

#End Region ' Initialize Home Tab Charts

#Region "Initialize Chart Tabs"

#Region "Initialize Active Insulin Chart"

    ''' <summary>
    '''  Initializes the Active Insulin Tab chart, including chart area, axes, series,
    '''  and legend. This method sets up the chart for displaying active
    '''  insulin on board (IOB) and related data.
    ''' </summary>
    ''' <remarks>
    '''  - Clears any existing controls from the panel.
    '''  - Creates and configures the chart and its area, including axis labels,
    '''    intervals, and colors.
    ''' - Adds all required series for displaying active insulin, basal,
    '''   auto correction, min basal, suspend, sensor glucose, markers, and time change.
    ''' - Adds the chart legend and title.
    ''' - Adds the chart to the panel.
    ''' </remarks>
    Friend Sub InitializeActiveInsulinTabChart()
        Me.ActiveInsulinChart?.Dispose()
        Me.SplitContainer1.Panel2.Controls.Clear()
        Me.ActiveInsulinChart =
            CreateChart(key:=NameOf(ActiveInsulinChart))
        Dim activeInsulinChartArea As ChartArea =
            CreateChartArea(containingChart:=Me.ActiveInsulinChart)
        Dim labelColor As Color =
            Me.ActiveInsulinChart.BackColor.ContrastingColor()

        With activeInsulinChartArea.AxisY
            .Interval = 2
            .IsInterlaced = False
            With .LabelStyle
                .Font = s_font12Bold
                .ForeColor = labelColor
                .Format = "{0}"
            End With
            With .MajorTickMark
                .Interval = 4
                .Enabled = False
            End With
            .Maximum = 25
            .Minimum = 0
            .Title = "Active Insulin"
            .TitleFont = s_font14Bold
            .TitleForeColor = labelColor
        End With
        Me.ActiveInsulinChart.ChartAreas.Add(item:=activeInsulinChartArea)
        _activeInsulinChartLegend =
            CreateChartLegend(legendName:=NameOf(_activeInsulinChartLegend))
        Me.ActiveInsulinChartTitle = CreateTitle(
            chartTitle:=$"Running Insulin On Board (IOB)",
            name:=NameOf(ActiveInsulinChartTitle),
            foreColor:=GetGraphLineColor(key:="Active Insulin"))
        Me.ActiveInsulinActiveInsulinSeries = CreateSeriesActiveInsulin()
        Me.ActiveInsulinTargetSeries = CreateSeriesLimitsAndTarget(
            limitsLegend:=_activeInsulinChartLegend,
            seriesName:=TargetSgSeriesName)

        Me.ActiveInsulinAutoCorrectionSeries = CreateSeriesBasal(
            name:=AutoCorrectionSeriesName,
            basalLegend:=_activeInsulinChartLegend,
            legendText:="Auto Correction",
            yAxisType:=AxisType.Secondary)
        Me.ActiveInsulinBasalSeries = CreateSeriesBasal(
            name:=BasalSeriesName,
            basalLegend:=_activeInsulinChartLegend,
            legendText:="Basal Series",
            yAxisType:=AxisType.Secondary)
        Me.ActiveInsulinMinBasalSeries = CreateSeriesBasal(
            name:=MinBasalSeriesName,
            basalLegend:=_activeInsulinChartLegend,
            legendText:="Min Basal",
            yAxisType:=AxisType.Secondary)

        Me.ActiveInsulinSuspendSeries =
            CreateSeriesSuspend(basalLegend:=_activeInsulinChartLegend)

        Me.ActiveInsulinSgSeries =
            CreateSeriesSg(sgLegend:=_activeInsulinChartLegend)
        Me.ActiveInsulinMarkerSeries =
            CreateSeriesWithoutVisibleLegend(YAxisType:=AxisType.Secondary)
        Me.ActiveInsulinTimeChangeSeries =
            CreateSeriesTimeChange(basalLegend:=_activeInsulinChartLegend)

        With Me.ActiveInsulinChart
            With .Series
                .Add(item:=Me.ActiveInsulinTargetSeries)
                .Add(item:=Me.ActiveInsulinTimeChangeSeries)

                .Add(item:=Me.ActiveInsulinActiveInsulinSeries)

                .Add(item:=Me.ActiveInsulinAutoCorrectionSeries)
                .Add(item:=Me.ActiveInsulinBasalSeries)
                .Add(item:=Me.ActiveInsulinMinBasalSeries)

                .Add(item:=Me.ActiveInsulinSgSeries)
                .Add(item:=Me.ActiveInsulinSuspendSeries)
                .Add(item:=Me.ActiveInsulinMarkerSeries)
            End With
            .Series(name:=SgSeriesName).EmptyPointStyle.BorderWidth = 4
            .Series(name:=SgSeriesName).EmptyPointStyle.Color = Color.Transparent
            .Series(name:=ActiveInsulinSeriesName).EmptyPointStyle.BorderWidth = 4
            .Series(name:=ActiveInsulinSeriesName).EmptyPointStyle.Color = Color.Transparent
            .Legends.Add(item:=_activeInsulinChartLegend)
        End With

        Me.ActiveInsulinChart.Titles.Add(item:=Me.ActiveInsulinChartTitle)
        Me.SplitContainer1.Panel2.Controls.Add(value:=Me.ActiveInsulinChart)
    End Sub

#End Region ' Initialize Active Insulin Chart

#Region "Initialize Treatment Markers Chart"

    ''' <summary>
    '''  Initializes the Treatment Markers tab chart, including chart area,
    '''  axes, series, and legend. This method sets up the chart for
    '''  displaying treatment details such as insulin delivery and sensor glucose readings.
    ''' </summary>
    ''' <remarks>
    '''  <list type="bullet">
    '''   <item>Clears any existing controls from the treatment details tab page.</item>
    '''   <item>
    '''    Creates and configures the chart and its area,
    '''   including axis labels, intervals, and colors.
    '''  </item>
    '''  <item>
    '''   Sets the maximum insulin delivery row based on the maximum basal per dose.
    '''    Adjusts the interval and label style for the Y-axis to
    '''    display insulin delivery values.
    '''  </item>
    '''  <item>
    '''    Adds all required series for displaying treatment markers. This includes
    '''    target sensor glucose, auto correction, basal series, min basal, suspend,
    '''    sensor glucose, markers, and time change.
    '''   </item>
    '''   <item>Sets the legend and title for the chart.</item>
    '''   <item>
    '''    Adds the chart to the treatment details tab page.
    '''   </item>
    '''  </list>
    ''' </remarks>
    Private Sub InitializeTreatmentMarkersChart()
        Me.TreatmentMarkersChart?.Dispose()
        Me.TabPage03TreatmentDetails.Controls.Clear()
        Me.TreatmentMarkersChart = CreateChart(key:=NameOf(TreatmentMarkersChart))
        Dim treatmentMarkersChartArea As ChartArea = CreateChartArea(containingChart:=Me.TreatmentMarkersChart)

        UpdateTreatmentInsulinRow()

        Dim baseColor As Color =
            Me.TreatmentMarkersChart.BackColor.ContrastingColor()

        With treatmentMarkersChartArea.AxisY
            Dim interval As Single = (TreatmentInsulinRow / 10).RoundToStep()
            .Interval = interval
            .IsInterlaced = False
            .IsMarginVisible = False
            With .LabelStyle
                .Font = s_font12Bold
                .ForeColor = baseColor
                .Format = $"{{0{DecimalSeparator}00}}"
            End With
            .LineColor = Color.FromArgb(alpha:=64, baseColor)
            With .MajorTickMark
                .Enabled = True
                .Interval = interval
                .LineColor = Color.FromArgb(alpha:=64, baseColor)
            End With
            .Maximum = TreatmentInsulinRow
            .Minimum = 0
            .Title = "Delivered Insulin"
            .TitleFont = s_font14Bold
            .TitleForeColor = baseColor
        End With

        Me.TreatmentMarkersChart.ChartAreas.Add(item:=treatmentMarkersChartArea)
        _treatmentMarkersChartLegend = CreateChartLegend(
            legendName:=NameOf(_treatmentMarkersChartLegend))

        Me.TreatmentMarkersChartTitle =
            CreateTitle(chartTitle:="Treatment Details",
                        name:=NameOf(TreatmentMarkersChartTitle),
                        foreColor:=Me.TreatmentMarkersChart.BackColor.ContrastingColor())
        Me.TreatmentTargetSeries =
            CreateSeriesLimitsAndTarget(
                limitsLegend:=_treatmentMarkersChartLegend,
                seriesName:=TargetSgSeriesName)
        Me.TreatmentAutoCorrectionSeries =
            CreateSeriesBasal(
                name:=AutoCorrectionSeriesName,
                basalLegend:=_treatmentMarkersChartLegend,
                legendText:="Auto Correction",
                yAxisType:=AxisType.Primary)
        Me.TreatmentBasalSeries =
            CreateSeriesBasal(
                name:=BasalSeriesName,
                basalLegend:=_treatmentMarkersChartLegend,
                legendText:="Basal Series",
                yAxisType:=AxisType.Primary)
        Me.TreatmentMinBasalSeries =
            CreateSeriesBasal(
                name:=MinBasalSeriesName,
                basalLegend:=_treatmentMarkersChartLegend,
                legendText:="Min Basal",
                yAxisType:=AxisType.Primary)

        Me.TreatmentSgSeries = CreateSeriesSg(sgLegend:=_treatmentMarkersChartLegend)
        Me.TreatmentMarkersSeries = CreateSeriesWithoutVisibleLegend(YAxisType:=AxisType.Primary)
        Me.TreatmentTimeChangeSeries = CreateSeriesTimeChange(basalLegend:=_treatmentMarkersChartLegend)
        Me.TreatmentSuspendSeries = CreateSeriesSuspend(basalLegend:=_treatmentMarkersChartLegend)

        With Me.TreatmentMarkersChart
            With .Series
                .Add(item:=Me.TreatmentTargetSeries)
                .Add(item:=Me.TreatmentSuspendSeries)
                .Add(item:=Me.TreatmentTimeChangeSeries)

                .Add(item:=Me.TreatmentAutoCorrectionSeries)
                .Add(item:=Me.TreatmentBasalSeries)
                .Add(item:=Me.TreatmentMinBasalSeries)

                .Add(item:=Me.TreatmentSgSeries)
                .Add(item:=Me.TreatmentMarkersSeries)
            End With
            .Legends.Add(item:=_treatmentMarkersChartLegend)
            .Series(name:=SgSeriesName).EmptyPointStyle.Color = Color.Transparent
            .Series(name:=SgSeriesName).EmptyPointStyle.BorderWidth = 4
            .Series(name:=BasalSeriesName).EmptyPointStyle.Color = Color.Transparent
            .Series(name:=BasalSeriesName).EmptyPointStyle.BorderWidth = 4
            .Series(name:=MarkerSeriesName).EmptyPointStyle.Color = Color.Transparent
            .Series(name:=MarkerSeriesName).EmptyPointStyle.BorderWidth = 4
        End With

        Me.TreatmentMarkersChart.Titles.Add(item:=Me.TreatmentMarkersChartTitle)
        Me.TabPage03TreatmentDetails.Controls.Add(value:=Me.TreatmentMarkersChart)
    End Sub

    Private Shared Sub UpdateTreatmentInsulinRow()
        Select Case MaxBasalPerDose
            Case < 0.5
                TreatmentInsulinRow = 0.5
            Case < 1
                TreatmentInsulinRow = 1
            Case < 1.5
                TreatmentInsulinRow = 1.5
            Case < 2
                TreatmentInsulinRow = 2
            Case Else
                TreatmentInsulinRow = (MaxBasalPerDose + GetMinBasal()).RoundToStep()
        End Select
    End Sub

#End Region ' Initialize Treatment Markers Chart

#End Region ' Initialize Chart Tabs

#End Region ' Initialize Charts

#Region "NotifyIcon Support"

    ''' <summary>
    '''  Updates the notification icon with the latest sensor glucose headerText
    '''  and displays a balloon tip if necessary.
    '''  This method is called to refresh the notification icon based on
    '''  the latest sensor glucose reading.
    ''' </summary>
    ''' <param name="sgString">The last sensor glucose headerText as a string.</param>
    Private Sub UpdateNotifyIcon(sgString As String)
        Try
            Dim sg As Single = If(NativeMmolL,
                                  PatientData.LastSG.SgMmolL,
                                  PatientData.LastSG.SgMgdL)
            Dim tipText As String
            Using bitmapText As New Bitmap(width:=16, height:=16)
                Using g As Graphics = Graphics.FromImage(bitmapText)
                    Dim backColor As Color
                    Select Case sg.ScaleSg()
                        Case < GetTirLowLimit()
                            backColor = Color.Yellow
                            tipText = $"SG below {GetTirLowLimitWithUnits()} {BgUnits}"
                            If _showBalloonTip Then
                                Me.NotifyIcon1.ShowBalloonTip(
                                    timeout:=10000,
                                    tipTitle:=$"CareLink™ Alert",
                                    tipText,
                                    tipIcon:=Me.ToolTip1.ToolTipIcon)
                            End If
                            _showBalloonTip = False
                        Case <= GetTirHighLimit()
                            backColor = Color.Green
                            _showBalloonTip = True
                        Case Else
                            backColor = Color.Red
                            If _showBalloonTip Then
                                tipText = $"SG above {GetTirHighLimitWithUnits()} {BgUnits}"
                                Me.NotifyIcon1.ShowBalloonTip(
                                    timeout:=10000,
                                    tipTitle:=$"CareLink™ Alert",
                                    tipText,
                                    tipIcon:=Me.ToolTip1.ToolTipIcon)
                            End If
                            _showBalloonTip = False
                    End Select

                    Dim s As String =
                        sgString.PadRight(totalWidth:=3).Substring(startIndex:=0, length:=3).Trim.PadLeft(totalWidth:=3)

                    Me.NotifyIcon1.Icon = CreateTextIcon(s, backColor)
                    Dim strBuilder As New StringBuilder(capacity:=100)
                    Dim dateSeparator As String = CultureInfo.CurrentUICulture.DateTimeFormat.DateSeparator
                    strBuilder.AppendLine(value:=Date.Now.ToShortDateTime.Remove(s:=$"{dateSeparator}{Date.Now.Year}"))
                    strBuilder.AppendLine(value:=$"Last SG {sgString} {BgUnits}")
                    If PatientData.ConduitInRange Then
                        If s_lastSgValue.IsSgInvalid Then
                            Me.TrendValueLabel.Text = EmptyString
                            Me.TrendValueLabel.Visible = False
                            _sgMiniDisplay.SetCurrentDeltaValue(deltaString:=EmptyString, delta:=0)
                        Else
                            Dim delta As Single = sg - s_lastSgValue
                            Dim deltaString As String = EmptyString
                            Dim provider As CultureInfo = CultureInfo.InvariantCulture

                            If sg.IsSgInvalid Then
                                Me.TrendValueLabel.Text = EmptyString
                                _sgMiniDisplay.SetCurrentDeltaValue(deltaString, delta:=0)
                            Else
                                deltaString =
                                    If(Math.Abs(value:=delta) < 0.001,
                                       "0",
                                       delta.ToString(format:=GetSgFormat(NativeMmolL, withSign:=True),
                                                      provider))

                                Me.TrendValueLabel.Text = deltaString
                                _sgMiniDisplay.SetCurrentDeltaValue(deltaString, delta)
                            End If
                            Me.TrendValueLabel.ForeColor = backColor
                            Dim value As String = $"SG Trend { deltaString}"
                            strBuilder.AppendLine(value)
                            Me.TrendValueLabel.Visible = True
                        End If
                    Else
                        Me.TrendValueLabel.Visible = False
                    End If
                    If PatientData?.ActiveInsulin?.HasValidAmount() Then
                        strBuilder.Append(value:=$"Active ins. {PatientData.ActiveInsulin.Amount:N3} U")
                    End If
                    Me.NotifyIcon1.Text = strBuilder.ToString()
                    Me.NotifyIcon1.Visible = True
                    s_lastSgValue = sg
                End Using
            End Using
        Catch ex As Exception
            ' ignore errors
        End Try
    End Sub

#End Region 'NotifyIcon Support

#Region "Scale Split Containers"

    ''' <summary>
    '''  Fixes the <see cref="SplitContainer"/> control's SplitterDistance
    '''  based on the current form scale.
    '''  This method is called to ensure that the SplitContainer's
    '''  splitter distance is correctly scaled when the form is resized or scaled.
    ''' </summary>
    ''' <param name="sp">The SplitContainer control to fix.</param>
    ''' <remarks>
    '''  The method adjusts the SplitterDistance based on the orientation
    '''  and fixed panel of the SplitContainer.
    ''' </remarks>
    Private Sub Fix(sp As SplitContainer)
        ' Scale factor depends on orientation
        Dim sc As Single = If(sp.Orientation = Orientation.Vertical,
                              _formScale.Width,
                              _formScale.Height)

        If sp.FixedPanel = FixedPanel.Panel1 Then
            sp.SplitterDistance =
                CInt(Math.Truncate(d:=Math.Round(a:=sp.SplitterDistance * sc)))
        ElseIf sp.FixedPanel = FixedPanel.Panel2 Then
            Dim cs As Integer =
                If(sp.Orientation = Orientation.Vertical,
                   sp.Panel2.ClientSize.Width,
                   sp.Panel2.ClientSize.Height)

            sp.SplitterDistance -= CInt(Math.Truncate(cs * sc)) - cs
        End If
    End Sub

    ''' <summary>
    '''  Recursively fixes the SplitContainer controls within the specified control.
    '''  This method is called to ensure that all SplitContainer controls
    '''  in the control hierarchy are fixed.
    ''' </summary>
    ''' <param name="c">The control containing SplitContainer controls to fix.</param>
    Private Sub Fix(c As Control)
        For Each child As Control In c.Controls
            If TypeOf child Is SplitContainer Then
                Dim sp As SplitContainer = CType(child, SplitContainer)
                Me.Fix(sp)
                Me.Fix(c:=sp.Panel1)
                Me.Fix(c:=sp.Panel2)
            Else
                Me.Fix(c:=child)
            End If
        Next child
    End Sub

#End Region ' Scale Split Containers

#Region "Update Home Tab"

    Private Shared Function GetFirstValueTimeStamp(sgs As List(Of SG)) As Date
        Dim offset As New TimeSpan(ticks:=0)
        For Each s As SG In sgs
            If s.Timestamp <> Date.MinValue Then
                Return s.Timestamp + offset
            End If
            offset += New TimeSpan(hours:=0, minutes:=5, seconds:=0)
        Next
        Return Date.MinValue
    End Function

    ''' <summary>
    '''  Returns a subtitle string for the summary chart based on the
    '''  current AutoMode state and basal pattern. If in AutoMode, the subtitle
    '''  reflects the AutoMode state and remaining time if in Safe Basal.
    '''  Otherwise, it returns the active basal pattern and rate.
    ''' </summary>
    ''' <returns>
    '''  A string representing the current subtitle for the summary chart.
    ''' </returns>
    Private Shared Function GetSubTitle() As String
        Dim title As String = EmptyString
        If InAutoMode Then
            Dim autoModeState As String =
                PatientData.TherapyAlgorithmState.AutoModeShieldState
            Select Case autoModeState
                Case "AUTO_BASAL"
                    title = If(Is700Series(),
                               "AutoMode",
                               "SmartGuard")

                Case "SAFE_BASAL"
                    title = autoModeState.ToTitle
                    Dim value As String = Nothing
                    Dim safeBasalDuration As Integer =
                            PatientData.TherapyAlgorithmState.SafeBasalDuration
                    If safeBasalDuration > 0 Then
                        If Not String.IsNullOrWhiteSpace(value) Then
                            title &= $", {TimeSpan.FromMinutes(safeBasalDuration):h\:mm} left."
                        End If
                    End If
            End Select
            If Debugger.IsAttached AndAlso Client IsNot Nothing Then
                Dim message As String = ""
                Client.IsTokenValid(message, log:=False)
                title &= $" - {message}"
            End If
        Else
            Dim pattern As String = BasalList.ActiveBasalPattern
            Return $"{pattern} rate = {BasalList.GetBasalPerHour} U Per Hour".CleanSpaces
        End If
        Return title
    End Function

    ''' <summary>
    '''  Determines whether to use advanced active insulin decay based on the current configuration and user settings.
    ''' </summary>
    ''' <returns>
    '''  True if advanced active insulin decay should be used;
    '''  otherwise, False.
    ''' </returns>
    Private Shared Function ShouldUseAdvancedAitDecay() As Boolean
        ' Advanced AIT decay is not supported for Flex configurations
        If IsFlexFit() Then
            Return False
        End If

        ' Otherwise, follow the current user's setting
        Return CurrentUser.UseAdvancedAitDecay = CheckState.Checked
    End Function

    ''' <summary>
    '''  Positions the controls in the panel of the home tab.
    ''' </summary>
    ''' <remarks>
    '''  This method centers the labels in the panel based on their names
    '''  and adjusts their positions accordingly.
    ''' </remarks>
    Private Sub PositionControlsInPanel()
        For Each ctrl As Control In Me.SplitContainer3.Panel2.Controls
            Dim parent As Control = ctrl.Parent
            If parent Is Nothing Then
                If Not Debugger.IsAttached Then
                    Exit Sub
                End If
                Const message As String = "The control must have a parent to center it."
                Throw New InvalidOperationException(message)
            End If
            If TypeOf ctrl Is Label Then
                Select Case ctrl.Name
                    Case NameOf(Me.LowTirComplianceLabel)
                        ctrl.CenterXOnParent(onLeftHalf:=True)

                    Case NameOf(Me.HighTirComplianceLabel)
                        ctrl.CenterXOnParent(onLeftHalf:=False)

                    Case NameOf(Me.TirMsgLabel)
                        ctrl.CenterXOnParent(onLeftHalf:=True)

                    Case NameOf(Me.TirValueLabel)
                        ctrl.CenterXOnParent(onLeftHalf:=True)

                    Case NameOf(Me.TiTRMgsLabel)
                        ctrl.CenterXOnParent(onLeftHalf:=False)

                    Case NameOf(Me.TiTRValueLabel)
                        ctrl.CenterXOnParent(onLeftHalf:=False)

                    Case NameOf(Me.TiTRMgsLabel2)
                        With Me.TiTRMgsLabel2
                            .Left = parent.Width - .Width - .Margin.Right
                        End With
                    Case Else
                        ctrl.CenterXOnParent()
                End Select
            End If
        Next
    End Sub

    ''' <summary>
    '''  Updates the Active Insulin headerText display on the main form
    '''  and mini display.
    ''' </summary>
    ''' <remarks>
    '''  If the active insulin headerText is available and non-negative,
    '''  it is formatted and displayed.
    '''  Otherwise, "Unknown" or "---" is shown.
    ''' </remarks>
    ''' <exception cref="ArithmeticException">
    '''  Thrown if an arithmetic error occurs while updating the active insulin headerText.
    ''' </exception>
    ''' <exception cref="ApplicationException">
    '''  Thrown if a general error occurs while updating the active insulin headerText.
    ''' </exception>
    Private Sub UpdateActiveInsulin()
        Try
            Dim activeInsulinStr As String
            If PatientData?.ActiveInsulin?.HasValidAmount() Then
                activeInsulinStr = $"Active Insulin {$"{PatientData.ActiveInsulin.Amount.FormatWithTrailingZero}"} U"
            ElseIf IsFlexFit() AndAlso _latestActiveInsulin >= 0 Then
                activeInsulinStr = $"Active Insulin Est. {_latestActiveInsulin.FormatWithTrailingZero} U"
            Else
                activeInsulinStr = $"Active Insulin --- U"
            End If
            Me.ActiveInsulinValue.Text = activeInsulinStr
            _sgMiniDisplay.ActiveInsulinTextBox.Text = activeInsulinStr
        Catch ex As ArithmeticException
            Debugger.Break()
            Throw New ArithmeticException(
                message:=$"{ex.DecodeException()} exception in {NameOf(UpdateActiveInsulin)}")
        Catch innerException As Exception
            Debugger.Break()
            Throw New ApplicationException(
                message:=$"{innerException.DecodeException()} exception in {NameOf(UpdateActiveInsulin)}",
                innerException)
        End Try
    End Sub

    ''' <summary>
    '''  Updates the Active Insulin chart with the latest data.
    ''' </summary>
    ''' <remarks>
    '''  Clears and repopulates the chart series with new data points
    '''  based on the current markers and user settings.
    '''  Calculates active insulin on board (IOB) for each 5-minute interval,
    '''  using all relevant markers.
    '''  Handles auto basal, manual basal, insulin, and low glucose suspended markers.
    '''  Updates the chart's Y axis maximum, plots suspend areas,
    '''  markers, sensor glucose series, and high/low/target limits.
    ''' </remarks>
    ''' <exception cref="ApplicationException">
    '''  Thrown if an error occurs while updating the chart.
    ''' </exception>
    Private Sub UpdateActiveInsulinChart()
        If Not ProgramInitialized Then
            Exit Sub
        End If

        Try
            Dim userEnabledAdvancedDecay As Boolean =
                CurrentUser.UseAdvancedAitDecay = CheckState.Checked
            ' Advanced AIT decay applies only To non-Flex configurations,
            ' and only if the current user has the setting turned on.
            Me.UseAdvanceAITDecayCheckBox.Checked = ShouldUseAdvancedAitDecay()
            If Me.ActiveInsulinChart Is Nothing Then
                Exit Sub
            End If
            With DirectCast(Me.ActiveInsulinChart.Annotations(name:=HoverCalloutName), CalloutAnnotation)
                .Visible = False
                .AnchorDataPoint = Nothing
                .Text = String.Empty
            End With
            For Each s As Series In Me.ActiveInsulinChart.Series
                s.Points.Clear()
            Next

            With Me.ActiveInsulinChart
                Const name As String = NameOf(ActiveInsulinChartTitle)
                .Titles(name).Text = $"Running Insulin On Board (IOB){BasalList.Subtitle()}"
                .ChartAreas(name:=NameOf(ChartArea)).UpdateChartAreaSgAxisX()

                If AllMarkers.Count = 0 Then
                    Exit Sub
                End If

                ' Order all markers by time and sum bolus amounts for the same key
                Dim timeOrderedMarkers As New SortedDictionary(Of OADate, Single)

                For Each markerWithIndex As IndexClass(Of Marker) In AllMarkers.WithIndex()
                    Dim marker As Marker = markerWithIndex.Value
                    Dim key As New OADate(asDate:=marker.GetMarkerTimestamp)
                    Dim bolusAmount As Single = 0
                    Dim shouldAdd As Boolean = False

                    Select Case marker.Type
                        Case "AUTO_BASAL_DELIVERY",
                             "MANUAL_BASAL_DELIVERY"
                            bolusAmount = marker.Data.DataValues.BolusAmount
                            shouldAdd = True

                        Case "INSULIN"
                            bolusAmount = marker.Data.DataValues.DeliveredFastAmount
                            shouldAdd = True

                        Case "LOW_GLUCOSE_SUSPENDED"
                            If PatientData.ConduitSensorInRange AndAlso
                                CurrentPdf?.IsValid AndAlso
                                Not InAutoMode Then

                                For Each kvp As KeyValuePair(Of OADate, Single) In GetManualBasalValues(markerWithIndex)
                                    If timeOrderedMarkers.ContainsKey(kvp.Key) Then
                                        timeOrderedMarkers(kvp.Key) += kvp.Value
                                    Else
                                        timeOrderedMarkers.Add(kvp.Key, kvp.Value)
                                    End If
                                Next
                            End If

                        Case "BG_READING",
                             "CALIBRATION",
                             "MEAL",
                             "TIME_CHANGE"
                            ' Ignored marker types

                        Case "OTHER"
                            ' Ignored marker types

                        Case "RESERVOIR_SET_CHANGE"
                            ' Ignored marker types

                        Case Else
                            Debugger.Break()
                    End Select

                    If shouldAdd Then
                        If timeOrderedMarkers.ContainsKey(key) Then
                            timeOrderedMarkers(key) += bolusAmount
                        Else
                            timeOrderedMarkers.Add(key, value:=bolusAmount)
                        End If
                    End If
                Next
                Dim upCount As Integer =
                    s_insulinTypes(key:=CurrentUser.InsulinTypeName).UpCount
                Dim windowSize As Integer =
                    CInt(s_insulinTypes(key:=CurrentUser.InsulinTypeName).AitHours * 12)
                Dim timestamp As Date = SgRecords(index:=0).Timestamp
                Dim insulinIncrements As Integer = CurrentUser.GetActiveInsulinIncrements
                ' set up table that holds active insulin for every 5 minutes
                If _remainingInsulinList.Count >= PatientData.Sgs.Count Then
                    If _remainingInsulinList.Count > PatientData.Sgs.Count + insulinIncrements Then
                        _remainingInsulinList.RemoveAt(index:=0)
                    End If
                    Dim n As Integer = _remainingInsulinList.Count - Math.Min(PatientData.Sgs.Count - 1, 0)
                    _remainingInsulinList = _remainingInsulinList.Take(count:=n).ToList()
                End If
                Dim currentMarker As Integer = 0
                For i As Integer = 0 To PatientData.Sgs.Count - 1
                    Dim initialInsulinLevel As Single = 0
                    Dim timeSpan As TimeSpan = FiveMinuteSpan * i
                    Dim firstValidOaTime As _
                        New OADate(asDate:=(timestamp + timeSpan).RoundDownToMinute())
                    While currentMarker < timeOrderedMarkers.Count AndAlso
                        timeOrderedMarkers.Keys(index:=currentMarker) <= firstValidOaTime

                        initialInsulinLevel += timeOrderedMarkers.Values(index:=currentMarker)
                        currentMarker += 1
                    End While
                    Dim item As New RunningActiveInsulin(firstValidOaTime,
                                                         initialInsulinLevel,
                                                         insulinIncrements,
                                                         upCount)
                    _remainingInsulinList.Add(item)
                Next

                .ChartAreas(name:=NameOf(ChartArea)).AxisY2.Maximum = GetYMaxNativeMmolL()
                ' walk all markers, adjust active insulin and then add new markerWithIndex
                Dim maxActiveInsulin As Double = 0
                Dim count As Integer = CurrentUser.GetActiveInsulinIncrements
                Dim startIndex As Integer = _remainingInsulinList.Count - PatientData.Sgs.Count
                For i As Integer = startIndex To startIndex + PatientData.Sgs.Count - 1
                    If i < windowSize - 1 Then
                        With Me.ActiveInsulinActiveInsulinSeries
                            .Points.AddXY(xValue:=_remainingInsulinList(index:=i).OaDateTime, yValue:=Double.NaN)
                            .Points.Last.IsEmpty = True
                        End With
                        If i > 0 Then
                            _remainingInsulinList.AdjustList(start:=0, count)
                        End If
                        Continue For
                    End If
                    Dim start As Integer = i - count + 1
                    Dim sum As Double = _remainingInsulinList.ConditionalSum(index:=start, count)
                    _latestActiveInsulin = CSng(sum)
                    maxActiveInsulin = Math.Max(sum, maxActiveInsulin)
                    With Me.ActiveInsulinActiveInsulinSeries
                        .Points.AddXY(xValue:=_remainingInsulinList(index:=i).OaDateTime, yValue:=sum)
                    End With
                    _remainingInsulinList.AdjustList(start, count)
                Next

                .ChartAreas(name:=NameOf(ChartArea)).AxisY.Maximum = Math.Ceiling(maxActiveInsulin) + 1
                .PlotSuspendArea(SuspendSeries:=Me.ActiveInsulinSuspendSeries)
                .PlotMarkers(timeChangeSeries:=Me.ActiveInsulinTimeChangeSeries,
                             markerInsulinDictionary:=s_activeInsulinMarkers,
                             markerMealDictionary:=Nothing,
                             markerOtherDictionary:=Nothing,
                             markerTimeChangedDictionary:=s_activeTimeChangedMarkers)
                .PlotSgSeries(HomePageMealRow:=GetYMinNativeMmolL())
                .PlotHighLowLimitsAndTargetSg(targetSgOnly:=True)
            End With
            Application.DoEvents()
        Catch innerException As Exception
            Debugger.Break()
            Throw New ApplicationException(
                message:=$"{innerException.DecodeException()} exception in {NameOf(UpdateActiveInsulinChart)}",
                innerException)
        End Try
    End Sub

    ''' <summary>
    '''  Updates all summary chart series with the latest data and settings.
    ''' </summary>
    ''' <remarks>
    '''  <para>
    '''   Clears and repopulates the chart series for the summary chart,
    '''   including suspend areas, markers, sensor glucose series, and high/low/target limits.
    ''' </para>
    ''' <para>
    '''  The chart title is updated with the current subtitle.
    '''  This method should be called after data changes to refresh the summary chart display.
    ''' </para>
    ''' </remarks>
    ''' <exception cref="ApplicationException">
    '''  Thrown if an error occurs while plotting markers in the summary chart.
    ''' </exception>
    Private Sub UpdateAllSummarySeries()
        Try
            With Me.SummaryChart
                With DirectCast(.Annotations(name:=HoverCalloutName), CalloutAnnotation)
                    .Visible = False
                    .AnchorDataPoint = Nothing
                    .Text = String.Empty
                End With
                For Each s As Series In .Series
                    s.Points.Clear()
                Next
                .ChartAreas(name:=NameOf(ChartArea)).UpdateChartAreaSgAxisX()
                .Titles(index:=0).Text = $"Status - {GetSubTitle()}"
                .PlotSuspendArea(SuspendSeries:=Me.SummarySuspendSeries)
                .PlotTempTargetArea(Me.SummaryTempTargetSeries)
                .PlotMarkers(
                    timeChangeSeries:=Me.SummaryTimeChangeSeries,
                    markerInsulinDictionary:=s_summaryMarkersInsulin,
                    markerMealDictionary:=s_summaryMarkersMeal,
                    markerOtherDictionary:=s_summaryMarkersOther,
                    markerTimeChangedDictionary:=s_summaryMarkersTimeChanged)
                .PlotSgSeries(HomePageMealRow:=GetYMinNativeMmolL())
                .PlotHighLowLimitsAndTargetSg(targetSgOnly:=False)
            End With
        Catch innerException As Exception
            Debugger.Break()
            Dim str As String = innerException.DecodeException()
            Dim message As String = $"{str} exception while plotting Markers in {NameOf(UpdateAllSummarySeries)}"
            Throw New ApplicationException(message, innerException)
        End Try
    End Sub

    ''' <summary>
    '''  Updates the Auto Mode shield display on the home tab.
    '''  This method updates the shield bitmap, last sensor glucose time,
    '''  and shield units label based on the current sensor state.
    ''' </summary>
    ''' <remarks>
    '''  The shield bitmap is set based on the sensor state, and the last
    '''  sensor glucose time and shield units are displayed accordingly.
    ''' </remarks>
    Private Sub UpdateAutoModeShield()
        Try
            Dim now As Date = LocalPumpTime()
            If PatientData.Sgs.Count <> 0 Then
                Dim lastUpdate As Date = GetFirstValueTimeStamp(PatientData.Sgs)
                Dim age As TimeSpan = now - lastUpdate
                Dim minutesAgo As Long = CLng(Math.Round(value:=age.TotalMinutes,
                                                         mode:=MidpointRounding.AwayFromZero))
                Select Case minutesAgo
                    Case Is > 10
                        ' Display something for offline data
                        Me.LastSgOrExitTimeLabel.Text = $"Offline"
                    Case Is > 0
                        Me.LastSgOrExitTimeLabel.Text = $"{minutesAgo.ToHrMinText} ago"
                    Case Else
                        Me.LastSgOrExitTimeLabel.Text = "Now"
                End Select
            Else
                If Not Me.LastSgOrExitTimeLabel.Text.Contains(value:="ago") AndAlso
                    Not Me.LastSgOrExitTimeLabel.Text.Contains(value:="Now") Then

                    Me.LastSgOrExitTimeLabel.Text = "Unknown"
                End If
            End If
            Me.ShieldUnitsLabel.Text = BgUnits
            If PatientData.TherapyAlgorithmState IsNot Nothing Then
                InAutoMode = PatientData.TherapyAlgorithmState.AutoModeReadinessState = "NO_ACTION_REQUIRED" _
                    AndAlso s_basalTypes.Contains(value:=PatientData.TherapyAlgorithmState.AutoModeShieldState)
            End If

            With Me.SmartGuardShieldPictureBox
                If InAutoMode Then
                    .Image = Nothing
                    Select Case PatientData.SensorState
                        Case "CALIBRATION_REQUIRED"
                            .UpdatePictureBox(imageId:=ImageEnum.ShieldDisabled)

                        Case "NO_ERROR_MESSAGE",
                             "CALIBRATING"
                            If PumpBannerState IsNot Nothing AndAlso PumpBannerState.Count > 0 Then
                                Select Case PumpBannerState.Last()(key:="Type")
                                    Case "TEMP_TARGET"
                                        .UpdatePictureBox(imageId:=ImageEnum.SmartGuardShieldExercise)
                                    Case "DELIVERY_SUSPEND",
                                         "LOAD_RESERVOIR",
                                         "RESERVOIR_SET_CHANGE"
                                        .UpdatePictureBox(imageId:=ImageEnum.SmartGuardShield)
                                    Case Else
                                        Debugger.Break()
                                End Select
                            Else
                                .UpdatePictureBox(imageId:=ImageEnum.SmartGuardShield)
                            End If

                        Case "RECONNECTING_TO_PUMP"
                            Debugger.Break()

                        Case "WARM_UP"
                            .UpdatePictureBox(imageId:=ImageEnum.ShieldDisabled)
                        Case "UNKNOWN"
                            .UpdatePictureBox(imageId:=ImageEnum.FlexActiveInsulinReset)
                        Case Else
                            .UpdatePictureBox(imageId:=ImageEnum.SmartGuardShield)
                    End Select
                    Me.ShieldUnitsLabel.Visible = True
                Else
                    .Image = Nothing
                    Me.ShieldUnitsLabel.Visible =
                        PatientData.SensorState = "NO_ERROR_MESSAGE"
                End If
            End With
            Me.LastSgOrExitTimeLabel.Visible = True

            Dim message As String = EmptyString
            If PatientData.LastSG.Sg.IsSgValid Then
                Me.SensorMessageLabel.Visible = False
                Dim sgString As String = PatientData.LastSG.ToNativeString()
                Me.CurrentSgLabel.Text = sgString
                Me.CurrentSgLabel.CenterXYOnParent(verticalOffset:=-(Me.ShieldUnitsLabel.Height + 10))
                Me.CurrentSgLabel.Visible = True
                Me.ShieldUnitsLabel.CenterLabelOnParent()
                Me.ShieldUnitsLabel.Top = Me.CurrentSgLabel.Bottom + 2
                Me.UpdateNotifyIcon(sgString)
                Dim displayValue As Single = If(NativeMmolL,
                                                PatientData.LastSG.SgMmolL,
                                                PatientData.LastSG.SgMgdL)
                _sgMiniDisplay.SetCurrentSgString(sgString, f:=displayValue)
                message = SG.FormatSensorMessage(key:=PatientData.SensorState, truncate:=True)
                Me.LastSgOrExitTimeLabel.Visible = True
            Else
                Dim displayValue As Single = If(NativeMmolL,
                                                PatientData.LastSG.SgMmolL,
                                                PatientData.LastSG.SgMgdL)
                _sgMiniDisplay.SetCurrentSgString(sgString:="---", f:=displayValue)
                Me.CurrentSgLabel.Visible = False
                Me.LastSgOrExitTimeLabel.Visible = False
                Me.SensorMessageLabel.Visible = True
                Me.SensorMessageLabel.BackColor = Color.Transparent

                message = SG.FormatSensorMessage(key:=PatientData.SensorState, truncate:=True)
                Select Case PatientData.SensorState
                    Case "UNKNOWN"
                        Me.SensorMessageLabel.Text = message
                        Me.SensorMessageLabel.CenterXYOnParent(verticalOffset:=-5)
                    Case "WARM_UP"
                        Dim timeRemaining As String = EmptyString
                        If SystemStatusTimeRemaining.TotalMilliseconds > 0 Then
                            timeRemaining = SystemStatusTimeRemaining.ToFormattedTimeSpan(unit:="hr")
                            Me.SensorMessageLabel.Text = $"{message.Remove(s:="...")}{vbCrLf}{timeRemaining}"
                            Me.SensorMessageLabel.CenterXYOnParent(verticalOffset:=-5)
                        Else
                            Me.SensorMessageLabel.Text = message
                            Me.SensorMessageLabel.CenterXYOnParent(verticalOffset:=-5)
                        End If
                    Case "CALIBRATION_REQUIRED"
                    Case Else
                        Me.SensorMessageLabel.Text = message
                End Select
                Me.SensorMessageLabel.Visible = True
                Me.ShieldUnitsLabel.Visible = False
                Application.DoEvents()
            End If
        Catch innerException As Exception
            Debugger.Break()
            Throw New ApplicationException(
                message:=$"{innerException.DecodeException()} exception in {NameOf(UpdateAutoModeShield)}",
                innerException)
        End Try
        Application.DoEvents()
    End Sub

    ''' <summary>
    '''  Updates the calibration time remaining display on the home tab.
    '''  This method updates the calibration due bitmap based on the current sensor state
    '''  and time to next calibration.
    ''' </summary>
    ''' <remarks>
    '''  The calibration due bitmap is set based on the time remaining for calibration
    '''  and the sensor state.
    '''  If the sensor is in range, the bitmap is updated to reflect the calibration status:
    '''  - If the time to next calibration is unknown (>= Byte.MaxValue),
    '''    a default arc is shown.
    '''  - If calibration is due now (0 hours), the bitmap reflects whether
    '''    calibration is not ready or required.
    '''  - If the time to next calibration is -1, the bitmap is cleared.
    '''  - Otherwise, the bitmap shows a progress arc for the remaining minutes.
    '''  The bitmap is only visible if the sensor is in range.
    ''' </remarks>
    Private Sub UpdateCalibrationTimeRemaining()
        Try
            Me.CalibrationDueImage.Image = Nothing
            If PatientData.ConduitInRange Then
                If PatientData.TimeToNextCalibHours >= Byte.MaxValue Then
                    Dim calibrationDot As Bitmap =
                        GetBitmapFromCache(imageId:=ImageEnum.CalibrationDotSmall,
                                           canvasSize:=Me.CalibrationDueImage.Size,
                                           contentMaxSize:=New Size(width:=28, height:=28),
                                           arcMinutes:=720)
                    Me.CalibrationDueImage.Image = calibrationDot
                ElseIf PatientData.TimeToNextCalibHours = 0 Then
                    Dim notReady As Boolean =
                        PatientData.SystemStatusMessage =
                            "WAIT_TO_CALIBRATE" OrElse
                            PatientData.SensorState = "WARM_UP" OrElse
                            PatientData.SensorState = "CHANGE_SENSOR"
                    If notReady Then
                        Me.CalibrationDueImage.UpdatePictureBox(imageId:=ImageEnum.CalibrationNotReady)
                    Else
                        Dim calibrationDotRed As Bitmap =
                            GetBitmapFromCache(imageId:=ImageEnum.CalibrationDotRedSmall,
                                               canvasSize:=Me.CalibrationDueImage.Size,
                                               contentMaxSize:=New Size(width:=28, height:=28),
                                               arcMinutes:=TimeToNextCalibrationMinutes)
                        Me.CalibrationDueImage.Image = calibrationDotRed
                    End If
                ElseIf TimeToNextCalibrationMinutes = -1 Then
                    ' already handled above
                Else
                    Me.CalibrationDueImage.Image =
                        GetBitmapFromCache(imageId:=ImageEnum.CalibrationDotSmall,
                                           canvasSize:=Me.CalibrationDueImage.Size,
                                           contentMaxSize:=New Size(width:=28, height:=28),
                                           arcMinutes:=TimeToNextCalibrationMinutes)
                End If
            End If
            Me.CalibrationDueImage.Visible = PatientData.ConduitInRange
        Catch innerException As Exception
            Debugger.Break()
            Throw New ApplicationException(
                message:=$"{innerException.DecodeException()} exception in {NameOf(UpdateCalibrationTimeRemaining)}",
                innerException)
        End Try

        Application.DoEvents()
    End Sub

    ''' <summary>
    '''  Updates the Treatment Markers chart with the latest data and settings.
    ''' </summary>
    ''' <remarks>
    '''  This method updates the Treatment Markers chart title, axes, and series.
    '''  It plots suspend areas, treatment markers, sensor glucose series,
    '''  and high/low/target limits.
    '''  If the program is not initialized, the method exits without making changes.
    '''  Any exceptions encountered during the update are caught, the debugger is stopped,
    '''  and an <see cref="ApplicationException"/> is thrown.
    ''' </remarks>
    Private Sub UpdateChartTreatment()
        If Not ProgramInitialized Then
            Exit Sub
        End If
        Try
            With Me.TreatmentMarkersChart
                Dim callout As CalloutAnnotation = DirectCast(.Annotations(name:=HoverCalloutName), CalloutAnnotation)
                callout.Visible = False
                callout.AnchorDataPoint = Nothing
                callout.Text = String.Empty
                For i As Integer = .Annotations.Count - 1 To 0 Step -1
                    If .Annotations(index:=i) IsNot callout Then
                        .Annotations.RemoveAt(index:=i)
                    End If
                Next
                For Each s As Series In .Series
                    s.Points.Clear()
                Next
                UpdateTreatmentInsulinRow()
                Dim axis As Axis = .ChartAreas(name:=NameOf(ChartArea)).AxisY
                Dim interval As Single = (TreatmentInsulinRow / 10).RoundToStep()
                axis.Maximum = TreatmentInsulinRow
                axis.Interval = interval
                axis.MajorTickMark.Interval = interval
                .Titles(name:=NameOf(TreatmentMarkersChartTitle)).Text = $"Treatment Details{BasalList.Subtitle()}"
                .ChartAreas(name:=NameOf(ChartArea)).UpdateChartAreaSgAxisX()
                .PlotSuspendArea(SuspendSeries:=Me.TreatmentSuspendSeries)
                .PlotTreatmentMarkers(Me.TreatmentTimeChangeSeries)
                .PlotSgSeries(HomePageMealRow:=GetYMinNativeMmolL())
                .PlotHighLowLimitsAndTargetSg(targetSgOnly:=True)
            End With
        Catch innerException As Exception
            Debugger.Break()
            Throw New ApplicationException(
                message:=$"{innerException.DecodeException()} exception in {NameOf(UpdateChartTreatment)}",
                innerException)
        End Try
        Application.DoEvents()
    End Sub

    ''' <summary>
    '''  Updates the dosing and carbs information on the home tab.
    '''  This method calculates and displays the total insulin
    '''  doses, basal rates, auto corrections, manual boluses,
    '''  and carbs for the last 24 hours.
    ''' </summary>
    ''' <remarks>
    '''  The method iterates through markers to calculate total
    '''  doses and updates the corresponding labels on the form.
    ''' </remarks>
    Private Sub UpdateDosingAndCarbs()
        s_totalAutoCorrection = 0
        s_totalBasal = 0
        s_totalCarbs = 0
        s_totalDailyDose = 0
        s_totalManualBolus = 0

        For Each markerWithIndex As IndexClass(Of Marker) In AllMarkers.WithIndex()
            Dim marker As Marker = markerWithIndex.Value
            Select Case marker.Type
                Case "INSULIN"
                    Dim deliveredAmount As String =
                        marker.Data.DataValues.DeliveredFastAmount.ToString
                    s_totalDailyDose += deliveredAmount.ParseSingle().RoundToStep()
                    Select Case marker.Data.DataValues.ActivationType
                        Case "AUTOCORRECTION"
                            s_totalAutoCorrection += deliveredAmount.ParseSingle().RoundToStep()
                        Case "MANUAL", "RECOMMENDED", "UNDETERMINED"
                            s_totalManualBolus += deliveredAmount.ParseSingle().RoundToStep()
                    End Select

                Case "AUTO_BASAL_DELIVERY"
                    Dim amount As Single =
                        marker.Data.DataValues.BolusAmount.RoundToStep()
                    s_totalBasal += amount
                    s_totalDailyDose += amount
                Case "MANUAL_BASAL_DELIVERY"
                    Dim amount As Single =
                        marker.Data.DataValues.BolusAmount.RoundToStep()
                    s_totalBasal += amount
                    s_totalDailyDose += amount
                Case "MEAL"
                    s_totalCarbs +=
                        marker.Data.DataValues.Amount.RoundToStep()
                Case "CALIBRATION"
                    ' IGNORE HERE
                Case "BG_READING"
                    ' IGNORE HERE
                Case "LOW_GLUCOSE_SUSPENDED"
                    ' IGNORE HERE
                Case "OTHER"
                    ' IGNORE HERE
                Case "TIME_CHANGE"
                    ' IGNORE HERE
                Case "RESERVOIR_SET_CHANGE"
                    ' IGNORE HERE
                Case Else
                    Debugger.Break()
            End Select
        Next

        If s_totalBasal = 0 AndAlso CurrentPdf?.IsValid Then
            Dim activeBasalRecords As List(Of BasalRateRecord) =
                GetActiveBasalRateRecords()

            If activeBasalRecords.Count > 0 Then
                Dim startTime As TimeOnly
                Dim endTime As TimeOnly
                If activeBasalRecords.Count = 1 Then
                    s_totalBasal = activeBasalRecords(index:=0).UnitsPerHr * 24
                    s_totalDailyDose += s_totalBasal
                Else
                    For Each e As IndexClass(Of BasalRateRecord) In activeBasalRecords.WithIndex
                        Dim basalRate As BasalRateRecord = e.Value
                        startTime = basalRate.Time
                        endTime =
                            If(e.IsLast,
                               New TimeOnly(hour:=23, minute:=59, second:=59, millisecond:=999),
                               activeBasalRecords(index:=e.Index + 1).Time)

                        Dim theTS As TimeSpan = endTime - startTime
                        Dim periodInHours As Double =
                            theTS.Hours + (theTS.Minutes / 60) + (theTS.Seconds / 3600)

                        s_totalBasal += CSng(periodInHours * basalRate.UnitsPerHr)
                    Next
                    s_totalDailyDose += s_totalBasal
                End If
            End If
        End If

        Dim totalPercent As String =
            If(s_totalDailyDose = 0,
               "???",
               $"{CInt(s_totalBasal / s_totalDailyDose * 100)}")

        Dim provider As CultureInfo = CultureInfo.CurrentUICulture
        Me.Last24HrBasalUnitsLabel.Text = String.Format(provider, format:=$"{s_totalBasal:F1} U")
        Me.Last24HrBasalPercentLabel.Text = $"{totalPercent}%"

        Me.Last24HrTotalInsulinUnitsLabel.Text = String.Format(provider, format:=$"{s_totalDailyDose:F1} U")

        If s_totalAutoCorrection > 0 Then
            Me.Last24HrAutoCorrectionLabel.Visible = True
            Me.Last24HrAutoCorrectionUnitsLabel.ForeColor = Color.LightGray
            Me.Last24HrAutoCorrectionUnitsLabel.Text =
                String.Format(provider, format:=$"{s_totalAutoCorrection:F1} U")
            Me.Last24HrAutoCorrectionLabel.ForeColor = Color.LightGray
            Me.Last24HrAutoCorrectionUnitsLabel.Visible = True
            If s_totalDailyDose > 0 Then
                totalPercent = CInt(s_totalAutoCorrection / s_totalDailyDose * 100).ToString
            End If
            Me.Last24HrAutoCorrectionPercentLabel.ForeColor = Color.LightGray
            Me.Last24HrAutoCorrectionPercentLabel.Visible = True
            Me.Last24HrAutoCorrectionPercentLabel.Text = $"{totalPercent}%"
            Me.Last24HrAutoCorrectionPercentLabel.ForeColor = Color.LightGray
            If s_totalDailyDose > 0 Then
                totalPercent = CInt(s_totalManualBolus / s_totalDailyDose * 100).ToString
            End If
            Me.Last24HrMealBolusUnitsLabel.Text = String.Format(provider, format:=$"{s_totalManualBolus:F1} U")
            Me.Last24HrMealBolusPercentLabel.Text = $"{totalPercent}%"
        Else
            Me.Last24HrAutoCorrectionLabel.ForeColor = Color.FromArgb(red:=64, green:=64, blue:=64)
            If AutoModeStatusMarkers.Count = 0 Then
                Me.Last24HrAutoCorrectionUnitsLabel.Visible = False
                Me.Last24HrAutoCorrectionPercentLabel.Visible = False
            Else
                Me.Last24HrAutoCorrectionUnitsLabel.ForeColor = Color.DarkGray
                Me.Last24HrAutoCorrectionPercentLabel.ForeColor = Color.DarkGray
                Me.Last24HrAutoCorrectionPercentLabel.Text = "0%"
            End If
            If s_totalDailyDose > 0 Then
                totalPercent = CInt(s_totalManualBolus / s_totalDailyDose * 100).ToString
            End If
            Me.Last24HrMealBolusUnitsLabel.Text = String.Format(provider, format:=$"{s_totalManualBolus:F1} U")
            Me.Last24HrMealBolusPercentLabel.Text = $"{totalPercent}%"
        End If
        Me.Last24HrAutoCorrectionUnitsLabel.Text = String.Format(provider, format:=$"{s_totalAutoCorrection:F1} U")
        Me.Last24HrCarbsValueLabel.Text = $"{s_totalCarbs} Grams{Superscript3}"
    End Sub

    ''' <summary>
    '''  Updates the insulin level display on the home tab.
    '''  This method updates the insulin level picture box and remaining
    '''  insulin units label based on the current reservoir level.
    ''' </summary>
    ''' <remarks>
    '''  The insulin level picture box is set based on the reservoir
    '''  level percentage, and the remaining insulin units are displayed accordingly.
    ''' </remarks>
    Private Sub UpdateInsulinLevel()
        Try
            Me.InsulinLevelPictureBox.SizeMode = PictureBoxSizeMode.CenterImage
            If Not PatientData.ConduitInRange Then
                Me.InsulinLevelPictureBox.UpdatePictureBox(imageId:=ImageEnum.ReservoirRemainsUnknown)
                Me.RemainingInsulinUnits.Text = "???U"
            Else
                Dim remainingUnits As Double =
                    PatientData.ReservoirRemainingUnits
                Me.RemainingInsulinUnits.Text = $"{remainingUnits:N1} U"
                Select Case PatientData.ReservoirLevelPercent
                    Case >= 85
                        Me.InsulinLevelPictureBox.UpdatePictureBox(imageId:=ImageEnum.ReservoirRemainsOver85Percent)
                    Case >= 71
                        Me.InsulinLevelPictureBox.UpdatePictureBox(imageId:=ImageEnum.ReservoirRemainsOver71Percent)
                    Case >= 57
                        Me.InsulinLevelPictureBox.UpdatePictureBox(imageId:=ImageEnum.ReservoirRemainsOver57Percent)
                    Case >= 43
                        Me.InsulinLevelPictureBox.UpdatePictureBox(imageId:=ImageEnum.ReservoirRemainsOver43Percent)
                    Case >= 29
                        Me.InsulinLevelPictureBox.UpdatePictureBox(imageId:=ImageEnum.ReservoirRemainsOver29Percent)
                    Case >= 15
                        Me.InsulinLevelPictureBox.UpdatePictureBox(imageId:=ImageEnum.ReservoirRemainsOver15Percent)
                    Case >= 1
                        Me.InsulinLevelPictureBox.UpdatePictureBox(imageId:=ImageEnum.ReservoirRemainsOver01Percent)
                    Case Else
                        Me.InsulinLevelPictureBox.UpdatePictureBox(imageId:=ImageEnum.ReservoirEmpty)
                End Select
            End If
        Finally
            Application.DoEvents()
        End Try
    End Sub

    ''' <summary>
    '''  Refreshes the DataGridViews that only change when new data arrives from the pump.
    ''' </summary>
    Private Sub UpdateOtherDataGridViews()
        Dim table As DataTable
        If PatientData.LastAlarm IsNot Nothing Then
            Dim classCollection1 As List(Of SummaryRecord) =
                GetSummaryRecords(jsonDictionary:=PatientData.LastAlarm.ToDictionary())
            UpdateSummaryTab(dgv:=Me.DgvLastAlarm,
                             classCollection:=classCollection1,
                             sort:=True, hideHeaderColumn:=True)
        Else
            Me.TlpLastAlarm.
                DisplayDataTable(Of LastAlarm)(table:=Nothing,
                                               className:=NameOf(LastAlarm),
                                               rowIndex:=ServerDataEnum.lastAlarm,
                                               hideRecordNumberColumn:=True)
        End If
        table = {PatientData.ActiveInsulin}.ToList().ToDataTable()
        Me.TlpActiveInsulin.
            DisplayDataTable(Of ActiveInsulin)(table,
                                               className:=NameOf(ActiveInsulin),
                                               rowIndex:=ServerDataEnum.activeInsulin,
                                               hideRecordNumberColumn:=True)

        table = LimitRecordsList.ToDataTable()
        Me.TlpLimits.
            DisplayDataTable(Of Limit)(table,
                                       className:=NameOf(Limit),
                                       rowIndex:=ServerDataEnum.limits)

        If PatientData.TherapyAlgorithmState IsNot Nothing Then
            Dim classCollection2 As List(Of SummaryRecord) =
                GetSummaryRecords(jsonDictionary:=PatientData.TherapyAlgorithmState.ToDictionary)
            UpdateSummaryTab(dgv:=Me.DgvTherapyAlgorithmState,
                             classCollection:=classCollection2,
                             sort:=False,
                             hideHeaderColumn:=True)
        End If

        table = BasalList.ClassCollection.ToDataTable()
        Me.TlpBasal.
            DisplayDataTable(Of Basal)(table,
                                       className:=NameOf(Basal),
                                       rowIndex:=ServerDataEnum.basal,
                                       hideRecordNumberColumn:=True)

        Me.UpdateMarkerTabs()
        Me.UpdateNotificationTabs()

        Me.MenuStartHere.Enabled = True
        ProgramInitialized = True
        Me.UpdateChartTreatment()
        Me.UpdateActiveInsulinChart()
        Me.UpdateActiveInsulin()

        Me.ShowHideLegends()

        If My.Settings.SystemAudioAlertsEnabled AndAlso
            My.Settings.SystemSpeechRecognitionThreshold <> 1 Then

            InitializeSpeechRecognition()
        Else
            CancelSpeechRecognition()
        End If
        ' Use CursorFinished to clear any cursor operations that may have been started
        ' during initialization. Do not call SetOwnerCursor directly here because
        ' initialization does multiple steps and may be coordinated with other
        ' reference-counted cursor operations elsewhere.
        ' Finish the cursor operation started at the beginning of UpdateAllTabPages,
        ' then assert there are no pending bindings or cursor operations. The
        ' assertion must run after CursorFinished so it observes the post-cleanup
        ' state rather than the intentionally-started operation.
        Me.CursorFinished(pumpMessages:=True)
    End Sub

    ''' <summary>
    '''  Updates the pump battery status display on the home tab.
    '''  This method updates the pump battery picture box and
    '''  remaining battery percentage label based on the current pump battery level.
    ''' </summary>
    ''' <remarks>
    '''  The pump battery picture box is set based on the battery level percentage,
    '''  and the remaining battery percentage is displayed accordingly.
    ''' </remarks>
    Private Sub UpdatePumpBattery()
        If Not PatientData.ConduitInRange Then
            Dim id As ImageEnum =
                If(IsFlexFit(),
                   ImageEnum.PumpBatteryFlexUnknown,
                   ImageEnum.PumpConnectivityToPhoneNotOK)

            Me.PumpBatteryPictureBox.UpdatePictureBox(id)

            Me.PumpBatteryRemaining1Label.Text = "Pump out"
            Me.PumpBatteryRemaining2Label.Text = "of range"
            Exit Sub
        End If

        If IsFlexFit() Then
            ' Ensure cached composed image is updated for flex battery state
            Me.SchedulePumpBatteryRefresh(pictureBox:=Me.PumpBatteryPictureBox)
        Else
            ' Read the battery level once and reuse the userName below so the
            ' UI is consistent and we don't reference an uninitialized variable.
            Dim batteryLeftPercent As Integer =
                PatientData.PumpBatteryLevelPercent

            Me.PumpBatteryRemaining2Label.Text = $"{Math.Abs(value:=batteryLeftPercent)}%"
            Select Case batteryLeftPercent
                Case > 90
                    Me.PumpBatteryPictureBox.UpdatePictureBox(imageId:=ImageEnum.PumpBattery780GFull)
                    Me.PumpBatteryRemaining1Label.Text = "Full"
                Case > 50
                    Me.PumpBatteryPictureBox.UpdatePictureBox(imageId:=ImageEnum.PumpBattery780GHigh)
                    Me.PumpBatteryRemaining1Label.Text = "High"
                Case > 25
                    Me.PumpBatteryPictureBox.UpdatePictureBox(imageId:=ImageEnum.PumpBattery780GMedium)
                    Me.PumpBatteryRemaining1Label.Text = "Medium"
                Case > 10
                    Me.PumpBatteryPictureBox.UpdatePictureBox(imageId:=ImageEnum.PumpBattery780GLow)
                    Me.PumpBatteryRemaining1Label.Text = "Low"
                Case Else
                    Me.PumpBatteryPictureBox.UpdatePictureBox(imageId:=ImageEnum.PumpBattery780GCritical)
                    Me.PumpBatteryRemaining1Label.Text = "Critical"
            End Select
        End If
    End Sub

    ''' <summary>
    '''  Updates the Time in Range chart with the latest data and settings.
    ''' </summary>
    ''' <remarks>
    '''  Clears and repopulates the chart series with new data points based
    '''  on the current patient data and user settings.
    ''' </remarks>
    Private Sub UpdateTimeInRange()
        If Me.TimeInRangeChart Is Nothing Then
            Exit Sub
        End If

        TimeInTightRange = GetTIR(tight:=True)
        Me.TirChartLabel.Text = GetTIR.AsString

        With Me.TimeInRangeChart
            With .Series(name:=NameOf(TimeInRangeSeries)).Points
                .Clear()
                Dim yValue As Single = PatientData.BelowHypoLimit.RoundSg() / 100
                .AddXY($"{GetBelowHypoLimit.Str}% Below {GetTirLowLimitWithUnits()}", yValue)
                .Last().Color = Color.Red
                .Last().BorderColor = Color.Black
                .Last().BorderWidth = 2
                yValue = PatientData.AboveHyperLimit.RoundSg() / 100
                .AddXY($"{GetAboveHyperLimit.Str}% Above {GetTirHighLimitWithUnits()}", yValue)
                .Last().Color = Color.Yellow
                .Last().BorderColor = Color.Black
                .Last().BorderWidth = 2
                Dim tir As UInteger = GetTIR.Percent
                If TimeInTightRange.Uint = tir Then
                    .AddXY($"{TimeInTightRange.Str}% In Tight Range = TIR", TimeInTightRange.Uint / 100)
                    .Last().Color = Color.LimeGreen
                    .Last().BorderColor = Color.Black
                    .Last().BorderWidth = 2
                ElseIf TimeInTightRange.Uint < tir Then
                    .AddXY($"{GetTIR.AsString}% In Range", (tir - TimeInTightRange.Uint) / 100)
                    .Last().Color = Color.DarkGreen
                    .Last().BorderColor = Color.Black
                    .Last().BorderWidth = 2
                    .AddXY($"{TimeInTightRange.Str}% In Tight Range", TimeInTightRange.Uint / 100)
                    .Last().Color = Color.LawnGreen
                    .Last().BorderColor = Color.Black
                    .Last().BorderWidth = 2
                Else
                    .AddXY($"{TimeInTightRange.Str}% In Tight Range", TimeInTightRange.Uint / 100)
                    .Last().Color = Color.LawnGreen
                    .Last().BorderColor = Color.Black
                    .Last().BorderWidth = 2
                    .AddXY($"{GetTIR.AsString}% In Range", (TimeInTightRange.Uint - tir) / 100)
                    .Last().Color = Color.Green
                    .Last().BorderColor = Color.Black
                    .Last().BorderWidth = 2
                End If
            End With
            .Series(NameOf(TimeInRangeSeries))("PieLabelStyle") = "Disabled"
            .Series(NameOf(TimeInRangeSeries))("PieStartAngle") = "270"
        End With

        Me.AboveHighLimitValueLabel.Text = $"{GetAboveHyperLimit.Str}%"
        Me.AboveHighLimitMessageLabel.Text = $"Above {GetTirHighLimitWithUnits()} {BgUnits}"
        Me.TirValueLabel.Text = $"{GetTIR.AsString}%"
        If GetTIR.Percent >= 70 Then
            Me.TirMsgLabel.ForeColor = Color.DarkGreen
            Me.TirValueLabel.ForeColor = Color.DarkGreen
        Else
            Me.TirMsgLabel.ForeColor = Color.Red
            Me.TirValueLabel.ForeColor = Color.Red
        End If

        Me.TiTRValueLabel.Text = $"{TimeInTightRange.Str}%"
        Me.TiTRMgsLabel2.Text = My.Forms.OptionsConfigureTiTR.GetTiTrMsg()
        If TimeInTightRange.Uint >= My.Settings.TiTrTreatmentTargetPercent Then
            Me.TiTRMgsLabel.ForeColor = Color.LimeGreen
            Me.TiTRMgsLabel2.ForeColor = Color.LimeGreen
            Me.TiTRValueLabel.ForeColor = Color.LimeGreen
        Else
            Me.TiTRMgsLabel.ForeColor = Color.Red
            Me.TiTRMgsLabel2.ForeColor = Color.Red
            Me.TiTRValueLabel.ForeColor = Color.Red
        End If

        Me.BelowLowLimitValueLabel.Text = $"{GetBelowHypoLimit.Str}%"
        Me.BelowLowLimitMessageLabel.Text = $"Below {GetTirLowLimitWithUnits()} {BgUnits}"
        Dim averageSgStr As String = PatientData.AverageSG.ToString
        Me.AverageSGValueLabel.Text =
            If(NativeMmolL,
               (PatientData.AverageSG / MmolLUnitsDivisor).RoundSg(),
               PatientData.AverageSG).ToString

        Me.AverageSGMessageLabel.Text = $"Average SG in {BgUnits}"

        ' Calculate Time in AutoMode

        If AutoModeStatusMarkers.Count = 0 AndAlso Not IsFlexFit() Then
            Me.SmartGuardLabel.Text = "SmartGuard 0%"
        ElseIf AutoModeStatusMarkers.Count = 1 Then
            Me.SmartGuardLabel.Text = "SmartGuard 100%"
        Else
            Try
                ' need to figure out %
                Dim autoModeStartTime As New Date
                Dim timeInAutoMode As TimeSpan = ZeroTickSpan
                Dim timestamp As Date
                For Each r As IndexClass(Of AutoModeStatus) In AutoModeStatusMarkers.WithIndex
                    If r.IsFirst Then
                        If r.Value.AutoModeOn OrElse AutoModeStatusMarkers.Count = 1 Then
                            autoModeStartTime = r.Value.Timestamp
                            timestamp = AutoModeStatusMarkers.First.Timestamp
                            timeInAutoMode += timestamp.AddDays(value:=1) - autoModeStartTime
                        End If
                    Else
                        If r.Value.AutoModeOn Then
                            If r.IsLast Then
                                timestamp = AutoModeStatusMarkers.First.Timestamp
                                timeInAutoMode += timestamp.AddDays(value:=1) - r.Value.Timestamp
                            Else
                                autoModeStartTime = r.Value.Timestamp
                            End If
                        Else
                            timeInAutoMode += r.Value.Timestamp - autoModeStartTime
                            autoModeStartTime = r.Value.Timestamp
                        End If
                    End If
                Next
                Me.SmartGuardLabel.Text =
                    If(timeInAutoMode >= OneDaySpan OrElse (AutoModeStatusMarkers.Count = 0 AndAlso IsFlexFit()),
                       "SmartGuard 100%",
                       $"SmartGuard {CInt(timeInAutoMode / OneDaySpan * 100)}%")
            Catch ex As Exception
                Debugger.Break()
                Me.SmartGuardLabel.Text = "SmartGuard ???%"
            End Try
        End If

        Dim compliance As TirCompliance = CalculateTirCompliance(readings:=GetValidSgRecords())

        If compliance.TotalCount = 0 Then
            Me.LowTirComplianceLabel.Text = EmptyString
            Me.HighTirComplianceLabel.Text = EmptyString
        Else
            UpdateTirComplianceLabel(label:=Me.LowTirComplianceLabel,
                                     direction:="Low",
                                     deviations:=compliance.LowDeviations,
                                     count:=compliance.LowCount)
            UpdateTirComplianceLabel(label:=Me.HighTirComplianceLabel,
                                     direction:="High",
                                     deviations:=compliance.HighDeviations,
                                     count:=compliance.HighCount)
        End If
        Me.PositionControlsInPanel()
    End Sub

    ''' <summary>
    '''  Updates the trend arrows display on the home tab.
    '''  This method updates the trend arrows label based on the
    '''  current sensor glucose trend headerText.
    ''' </summary>
    ''' <remarks>
    '''  The trend arrows label is set based on the last sensor glucose trend
    '''  headerText and is styled accordingly.
    ''' </remarks>
    Private Sub UpdateTrendArrows()
        If PatientData.ConduitInRange Then
            Dim key As String = PatientData.LastSGTrend
            Me.TrendArrowsLabel.Font = If(key = "NONE",
                                          s_font18Bold,
                                          s_font14Bold)

            Me.TrendArrowsLabel.Text = s_trends(key)
        End If
        Me.TrendSgLabel.Visible = PatientData.ConduitInRange
        Me.TrendValueLabel.Visible = PatientData.ConduitInRange
        Me.TrendArrowsLabel.Visible = PatientData.ConduitInRange
    End Sub

    ''' <summary>
    '''  Updates all tab pages with the latest data and settings.
    ''' </summary>
    ''' <param name="fromFile">Indicates whether the update is from a saved file.</param>
    ''' <remarks>
    '''  This method updates various components of the main form,
    '''  including data tables, charts, and labels,
    '''  based on the current patient data and system status.
    ''' </remarks>
    Friend Sub UpdateAllTabPages(fromFile As Boolean)
        If IsPatientDataEmpty() Then
            Exit Sub
        End If
        s_useLocalTimeZone = My.Settings.UseLocalTimeZone
        Me.MenuOptionsUseLocalTimeZone.Checked = s_useLocalTimeZone
        If s_useLocalTimeZone Then
            PumpTimeZoneInfo = TimeZoneInfo.Local
        Else
            SetPatientTimeZone(owner:=Me, timeZoneName:=PatientData.ClientTimeZoneName)
        End If
        Dim timeZoneChanged As Boolean = Not String.Equals(a:=_displayedTimeZoneId, b:=PumpTimeZoneInfo.Id,
                                                            comparisonType:=StringComparison.OrdinalIgnoreCase)
        If Not fromFile AndAlso Not timeZoneChanged AndAlso
           PatientData.LastMedicalDeviceDataUpdateServerTime = PreviousMedicalDeviceDataUpdateServerTime Then
            Exit Sub
        End If
        PreviousMedicalDeviceDataUpdateServerTime =
            PatientData.LastMedicalDeviceDataUpdateServerTime

        ' The server times change every minute but the SG, marker and basal data only change every 5 minutes.
        ' Chart data and DataGridViews are only refreshed when that data changes or a refresh is forced.
        Dim notificationHash As String = ComputeNotificationHash(json:=PatientDataElement)
        Dim sgHash As String = ComputeSgHash(json:=PatientDataElement)
        Dim stableHash As String = ComputeStableHash(json:=PatientDataElement)
        Dim forceRefresh As Boolean = fromFile OrElse Not ProgramInitialized OrElse timeZoneChanged
        Dim dataChanged As Boolean = forceRefresh OrElse stableHash <> s_lastStableDataHash
        Dim sgChanged As Boolean = forceRefresh OrElse sgHash <> s_lastSgHash
        Dim notificationChanged As Boolean = forceRefresh OrElse notificationHash <> s_lastNotificationHash

        CheckForUpdatesAsync(reportSuccessfulResult:=False)
        SyncLock _updatingLock
            IsFlexFitReset()
            _updating = True ' prevent paint
            Me.MenuStartHere.Enabled = False
            If fromFile Then
                Me.LoginStatus.Text = "Login Status: N/A From Saved File"
                Dim timestamp As Long = PatientData.LastMedicalDeviceDataUpdateServerTime
                If timestamp <> 0 Then
                    Dim instant As DateTimeOffset = DateTimeOffset.FromUnixTimeMilliseconds(milliseconds:=timestamp)
                    Dim zoneName As String = GetTimeZoneNameAtTime(zone:=PumpTimeZoneInfo, timestamp:=instant)
                    Me.StripStatusTimeZoneToolLabel.Text = $"{zoneName} from file"
                Else
                    Me.StripStatusTimeZoneToolLabel.Text = String.Empty
                End If
            Else
                Dim d As Date = LocalPumpTime()
                Dim msg As String = $"Last Update Time: {d:d} {d:t}"
                Me.SetLastUpdateTime(msg, isDaylightSavingTime:=PumpTimeZoneInfo.IsDaylightSavingTime(Date.UtcNow))
            End If
            Me.ShowCursorControls(showWhat:=CursorInfo.Hide1, showInfusionSet:=True)

            Try
                Me.CursorStarted(pumpMessages:=True)
            Catch
                Debugger.Break()
            End Try

            Me.UpdateAutoModeShield()
            Me.UpdateDataTables()
            _updating = False
        End SyncLock

        Me.UpdateTrendArrows()
        UpdateSummaryTab(dgv:=Me.DgvSummary,
                         classCollection:=ListOfSummaryRecords,
                         sort:=True,
                         hideHeaderColumn:=False)
        Me.UpdateCalibrationTimeRemaining()
        Me.UpdateInsulinLevel()
        Me.InfusionSetUpdate()
        Me.UpdatePumpBattery()
        Me.UpdateSensorLife()
        ThreadSafeForm1SensorDataUpdate()
        Me.UpdatePumpBannerStateTab()
        Me.UpdateDosingAndCarbs()
        If dataChanged Then
            Me.EnsureChartConfiguration(forceRebuild:=fromFile)
            Me.InitializeTimeInRangeArea()
            Me.UpdateTimeInRange()
            Me.UpdateAllSummarySeries()
            Me.ShowHideLegends()
        End If

        Me.FullNameLabel.Text =
            $"{PatientData.FirstName} {PatientData.LastName}"

        Dim mdi As MedicalDeviceInformation = PatientData.MedicalDeviceInformation
        Dim modelNumber As String = mdi.ModelNumber
        Me.ModelLabel.Text = $"{modelNumber} HW Version = {mdi.HardwareRevision}"
        Me.PumpNameLabel.Text = GetPumpFriendlyName()
        Me.ReadingsLabel.Text = $"{GetValidSgRecords().Count()}/{PatientData.Sgs.Count} SG Readings"

        Dim table As DataTable
        If sgChanged Then
            table = {PatientData.LastSG}.ToList().ToDataTable()
            Me.TlpLastSG.
                DisplayDataTable(Of SG)(table,
                                        className:=NameOf(LastSG),
                                        rowIndex:=ServerDataEnum.lastSG,
                                        hideRecordNumberColumn:=True)

            Dim keySelector As Func(Of SG, Integer) =
                Function(x As SG) As Integer
                    Return x.RecordNumber
                End Function
            Dim classCollection As List(Of SG) =
                SgRecords.OrderByDescending(keySelector).ToList()
            table = classCollection.ToDataTable()
            Me.TlpSgs.
                DisplayDataTable(Of SG)(table,
                                        dgv:=Me.DgvSGs,
                                        rowIndex:=ServerDataEnum.sgs)
            Me.DgvSGs.AutoSize = True
            Me.DgvSGs.Columns(index:=0).HeaderCell.SortGlyphDirection = SortOrder.Descending
        End If

        If dataChanged Then
            Me.UpdateOtherDataGridViews()
        End If
        If notificationChanged Then
            Me.UpdateNotificationTabs()
        End If

        Me.MenuStartHere.Enabled = True
        ProgramInitialized = True
        If dataChanged Then
            Me.UpdateChartTreatment()
            Me.UpdateActiveInsulinChart()
        End If
        Me.UpdateActiveInsulin()

        If dataChanged Then
            Me.ShowHideLegends()
        End If

        s_lastStableDataHash = stableHash
        s_lastSgHash = sgHash
        s_lastNotificationHash = notificationHash
        _displayedTimeZoneId = PumpTimeZoneInfo.Id

        If My.Settings.SystemAudioAlertsEnabled AndAlso
            My.Settings.SystemSpeechRecognitionThreshold <> 1 Then

            InitializeSpeechRecognition()
        Else
            CancelSpeechRecognition()
        End If
        ' Use CursorFinished to clear any cursor operations that may have been started
        ' during initialization. Do not call SetOwnerCursor directly here because
        ' initialization does multiple steps and may be coordinated with other
        ' reference-counted cursor operations elsewhere.
        ' Finish the cursor operation started at the beginning of UpdateAllTabPages,
        ' then assert there are no pending bindings or cursor operations. The
        ' assertion must run after CursorFinished so it observes the post-cleanup
        ' state rather than the intentionally-started operation.
        Me.CursorFinished(pumpMessages:=True)

        Me.SummaryChart.Invalidate()
        Me.ActiveInsulinChart.Invalidate()
        Me.TreatmentMarkersChart.Invalidate()
    End Sub

#End Region ' Update Home Tab

End Class
