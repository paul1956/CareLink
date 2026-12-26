' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Globalization
Imports System.Runtime.CompilerServices
Imports System.Windows.Forms.DataVisualization.Charting

Friend Module CreateChartItems

    Private ReadOnly s_mgdLValues As New List(Of Double) From {
        MmDl50Min,
        100,
        150,
        200,
        250,
        300,
        350,
        MmDl400Max}

    Private ReadOnly s_mmolLValues As List(Of Double) =
        s_mgdLValues.Select(selector:=Function(value As Double)
                                          Return value / CDbl(MmolLUnitsDivisor)
                                      End Function).ToList()

    ''' <summary>
    '''  Creates a base series with common properties for charting.
    '''  This method is used to create series for active insulin,
    '''  basal rates, limits, and sensor glucose values.
    ''' </summary>
    ''' <param name="name">The name of the series.</param>
    ''' <param name="legendText">The text displayed in the legend.</param>
    ''' <param name="borderWidth">The width of the border.</param>
    ''' <param name="yAxisType">The Y-axis type for the series.</param>
    ''' <returns>A Series object configured with the specified properties.</returns>
    Private Function CreateSeriesBase(name As String,
                                      legendText As String,
                                      borderWidth As Integer,
                                      yAxisType As AxisType) As Series

        Dim baseColor As Color = GetGraphLineColor(key:=legendText)
        Dim tmpSeries As New Series(name) With {
            .BorderColor = Color.FromArgb(alpha:=180, baseColor),
            .BorderWidth = borderWidth,
            .ChartArea = NameOf(ChartArea),
            .ChartType = SeriesChartType.Line,
            .Color = baseColor,
            .IsValueShownAsLabel = False,
            .LegendText = legendText,
            .ShadowColor = baseColor.ContrastingColor(),
            .XValueType = ChartValueType.DateTime,
            .YAxisType = yAxisType}
        Return tmpSeries
    End Function

    ''' <summary>
    '''  Creates a new chart with specified properties.
    '''  This method initializes a <see cref="Chart"/> control for displaying
    '''  data, setting its appearance, docking, and annotations.
    ''' </summary>
    ''' <param name="key">The name to assign to the chart instance.</param>
    ''' <returns>
    '''  A <see cref="Chart"/> object configured with the specified name
    '''  and default visual properties.
    ''' </returns>
    Friend Function CreateChart(key As String) As Chart
        Dim chart As New Chart With {
            .Anchor = AnchorStyles.Left Or AnchorStyles.Right,
            .BackColor = Color.Black,
            .BorderlineColor = Color.Black,
            .BorderlineDashStyle = ChartDashStyle.Solid,
            .BorderlineWidth = 2,
            .Dock = DockStyle.Fill,
            .Name = key,
            .TabIndex = 0}
        chart.Annotations.Add(New CalloutAnnotation With {.Name = HoverCalloutName, .Visible = False})
        Return chart
    End Function

    ''' <summary>
    '''  Creates a chart area with specific properties for displaying data in a chart.
    '''  This method configures the appearance and behavior of the chart area,
    '''  including axes, grid lines, labels, and colors.
    '''  It sets up both primary and secondary Y-axes, custom labels for mmol/L and mg/dL,
    '''  and X-axis formatting for time.
    ''' </summary>
    ''' <param name="containingChart">
    '''  The chart that will contain this chart area. Used to determine contrasting colors
    '''  and font settings.
    ''' </param>
    ''' <returns>
    '''  A <see cref="ChartArea"/> object configured with the specified properties
    '''  for use in charting.
    ''' </returns>
    Friend Function CreateChartArea(containingChart As Chart) As ChartArea
        Dim tmpChartArea As New ChartArea(name:=NameOf(ChartArea)) With {
            .BackColor = Color.FromArgb(red:=90, green:=107, blue:=87),
            .BorderColor = Color.FromArgb(alpha:=64, baseColor:=Color.DimGray),
            .BorderDashStyle = ChartDashStyle.Solid,
            .ShadowColor = Color.Transparent}

        Dim firstAxis As List(Of Double)
        Dim secondAxis As List(Of Double)
        If NativeMmolL Then
            firstAxis = s_mmolLValues
            secondAxis = s_mgdLValues
        Else
            firstAxis = s_mgdLValues
            secondAxis = s_mmolLValues
        End If

        With tmpChartArea
            Dim baseColor As Color = containingChart.BackColor.ContrastingColor()
            Dim labelFont As New Font(FamilyName,
                                      emSize:=12.0F,
                                      style:=FontStyle.Bold)

            With .AxisX
                .Interval = 2
                .IntervalType = DateTimeIntervalType.Hours
                .IsInterlaced = True
                .IsMarginVisible = True
                .LabelAutoFitStyle = LabelAutoFitStyles.IncreaseFont Or
                                     LabelAutoFitStyles.DecreaseFont Or
                                     LabelAutoFitStyles.WordWrap
                With .LabelStyle
                    .Font = labelFont
                    .ForeColor = baseColor
                    .Format = TimeWithoutMinuteFormat
                End With
                .LineColor = Color.FromArgb(alpha:=64, baseColor)
                With .MajorGrid
                    .Interval = 1
                    .IntervalOffsetType = DateTimeIntervalType.Hours
                    .IntervalType = DateTimeIntervalType.Hours
                    .LineColor = Color.FromArgb(alpha:=64, baseColor)
                End With
                .ScaleView.Zoomable = True
                With .ScrollBar
                    .BackColor = Color.White
                    .ButtonColor = Color.Lime
                    .IsPositionedInside = True
                    .LineColor = Color.Black
                    .Size = 15
                End With
            End With
            With .AxisY
                .InterlacedColor = Color.FromArgb(alpha:=120, baseColor:=Color.LightSlateGray)
                .IntervalAutoMode = IntervalAutoMode.FixedCount
                .IsInterlaced = True
                .IsLabelAutoFit = False
                .IsMarginVisible = False
                .IsStartedFromZero = False
                .Maximum = firstAxis.Last
                .Minimum = firstAxis.First
                With .LabelStyle
                    .Font = labelFont
                    .ForeColor = baseColor
                    .Format = GetChartAxisFormat(NativeMmolL)
                End With
                .LineColor = Color.FromArgb(alpha:=64, baseColor)
                With .MajorGrid
                    .Enabled = False
                End With
                .ScaleView.Zoomable = False
            End With

            With .AxisY2
                .Maximum = firstAxis.Last
                .Minimum = firstAxis.First

                .IsMarginVisible = False
                .IsStartedFromZero = False

                With .LabelStyle
                    .Font = labelFont
                    .ForeColor = baseColor
                    .Format = GetChartAxisFormat(NativeMmolL)
                End With
                .LineColor = Color.FromArgb(alpha:=64, baseColor)

                With .MajorGrid
                    .Interval = firstAxis(index:=0)
                    .LineColor = Color.FromArgb(alpha:=64, baseColor)
                End With
                With .MajorTickMark
                    .Enabled = True
                    .Interval = firstAxis(index:=0)
                    .LineColor = Color.FromArgb(alpha:=64, baseColor)
                End With

                Dim provider As CultureInfo = CultureInfo.CurrentUICulture
                For i As Integer = 0 To s_mmolLValues.Count - 1
                    Dim yMin As Double = firstAxis(index:=0)
                    Dim axisText As String = firstAxis(index:=i).ToString(format:=GetSgFormat(NativeMmolL), provider)
                    .CustomLabels.Add(
                        item:=New CustomLabel(
                            fromPosition:=firstAxis(index:=i) - yMin,
                            toPosition:=firstAxis(index:=i) + yMin,
                            text:=axisText,
                            labelRow:=0,
                            markStyle:=LabelMarkStyle.None) With {.ForeColor = baseColor})
                    Dim format As String = GetSgFormat(nativeMmolL:=Not NativeMmolL, withSign:=False)
                    axisText = secondAxis(index:=i).ToString(format, provider)
                    .CustomLabels.Add(
                        item:=New CustomLabel(
                            fromPosition:=firstAxis(index:=i) - yMin,
                            toPosition:=firstAxis(index:=i) + yMin,
                            text:=axisText,
                            labelRow:=1,
                            markStyle:=LabelMarkStyle.None) With {.ForeColor = baseColor})
                Next

                .Title = "Sensor Glucose Value"
                .TitleFont = New Font(family:=labelFont.FontFamily, emSize:=14)
                .TitleForeColor = baseColor
            End With
            With .CursorX
                .AutoScroll = True
                .AxisType = AxisType.Primary
                .Interval = 0
                .IsUserEnabled = True
                .IsUserSelectionEnabled = True
            End With
            With .CursorY
                .AutoScroll = False
                .AxisType = AxisType.Primary
                .Interval = 0
                .IsUserEnabled = False
                .IsUserSelectionEnabled = False
                .LineColor = Color.Transparent
            End With

        End With

        Return tmpChartArea
    End Function

    ''' <summary>
    '''  Creates a chart legend with specific properties.
    '''  This method is used to initialize a legend for displaying series information
    '''  in a chart.
    ''' </summary>
    ''' <param name="legendName">The name of the legend.</param>
    ''' <returns>A Legend object configured with the specified properties.</returns>
    Friend Function CreateChartLegend(legendName As String) As Legend
        Return New Legend(name:=legendName) With {
            .BackColor = Color.Gray,
            .BorderWidth = 0,
            .Docking = Docking.Bottom,
            .Enabled = Form1.MenuViewShowChartLegends.Checked,
            .Font = New Font(FamilyName, emSize:=20.0F, style:=FontStyle.Bold),
            .ForeColor = .BackColor.ContrastingColor(),
            .IsTextAutoFit = True}
    End Function

    ''' <summary>
    '''  Creates a series for displaying active insulin values in a chart.
    '''  This method is used to initialize a series specifically for active insulin data.
    ''' </summary>
    ''' <returns>A Series object configured for active insulin values.</returns>
    Friend Function CreateSeriesActiveInsulin() As Series
        Dim s As Series = CreateSeriesBase(
            name:=ActiveInsulinSeriesName,
            legendText:="Active Insulin",
            borderWidth:=4,
            yAxisType:=AxisType.Primary)
        s.MarkerColor = Color.Black
        s.MarkerSize = 4
        s.MarkerStyle = MarkerStyle.Circle
        Return s
    End Function

    ''' <summary>
    '''  Creates a series for displaying basal insulin values in a chart.
    '''  Method used to initialize a <see cref="Series"/> specifically for basal insulin data.
    ''' </summary>
    ''' <param name="name">The name of the <see cref="Series"/>.</param>
    ''' <param name="basalLegend">The legend associated with the basal insulin series.</param>
    ''' <param name="legendText">The text displayed in the legend for this series.</param>
    ''' <param name="yAxisType">The Y-axis type for the series.</param>
    ''' <returns>A <see cref="Series"/> object configured for basal insulin values.</returns>
    Friend Function CreateSeriesBasal(name As String,
                                      basalLegend As Legend,
                                      legendText As String,
                                      yAxisType As AxisType) As Series

        Dim s As Series = CreateSeriesBase(name, legendText, borderWidth:=2, yAxisType)
        s.IsVisibleInLegend = False
        Dim lineColor As Color = GetGraphLineColor(key:=legendText)
        Dim item As LegendItem
        Select Case legendText
            Case "Min Basal"
                lineColor = Color.FromArgb(alpha:=150, baseColor:=lineColor)
                item = New LegendItem(name:=legendText,
                                      color:=lineColor,
                                      image:=EmptyString)
                basalLegend.CustomItems.Add(item)
            Case "Auto Correction"
                item = New LegendItem(name:=legendText,
                                      color:=lineColor,
                                      image:=EmptyString)
                basalLegend.CustomItems.Add(item)
                basalLegend.CustomItems.Last.Enabled = False
            Case "Basal Series"
                item = New LegendItem(name:=legendText,
                                      color:=lineColor,
                                      image:=EmptyString)
                basalLegend.CustomItems.Add(item)
            Case Else
                Debugger.Break()
        End Select
        With s.EmptyPointStyle
            .BorderWidth = 2
            .Color = Color.Transparent
        End With
        Return s
    End Function

    ''' <summary>
    '''  Creates a series for displaying limits and target values in a chart.
    '''  This method is used to initialize series for high and low limits,
    '''  as well as the sensor glucose target.
    ''' </summary>
    ''' <param name="limitsLegend">The legend associated with the limits series.</param>
    ''' <param name="seriesName">The name of the series.</param>
    ''' <returns>A Series object configured for limit and target values.</returns>
    Friend Function CreateSeriesLimitsAndTarget(limitsLegend As Legend,
                                                seriesName As String) As Series

        Dim key As String
        Dim borderWidth As Integer = 2
        Select Case seriesName
            Case HighLimitSeriesName
                key = "High Alert"
            Case HighTiTRSeriesName
                key = "Tight Range High"
                borderWidth = 2
            Case LowLimitSeriesName
                key = "Low Alert"
            Case Else
                key = "SG Target"
                borderWidth = 2
        End Select

        Dim lineColor As Color = GetGraphLineColor(key)
        Dim s As Series = CreateSeriesBase(name:=seriesName,
                                           legendText:=key,
                                           borderWidth,
                                           yAxisType:=AxisType.Secondary)
        s.IsVisibleInLegend = False
        s.EmptyPointStyle.Color = Color.Transparent
        Dim item As New LegendItem(name:=key,
                                   color:=GetGraphLineColor(key),
                                   image:=EmptyString)
        limitsLegend.CustomItems.Add(item)
        Return s
    End Function

    ''' <summary>
    '''  Creates a series for displaying sensor glucose (SG) values in a chart.
    '''  This method is used to initialize a series specifically for sensor glucose data.
    ''' </summary>
    ''' <param name="sgLegend">The legend associated with the sensor glucose series.</param>
    ''' <returns>A Series object configured for sensor glucose values.</returns>
    Friend Function CreateSeriesSg(sgLegend As Legend) As Series
        Const legendText As String = "SG Series"
        Dim s As Series = CreateSeriesBase(
            name:=SgSeriesName,
            legendText,
            borderWidth:=4,
            yAxisType:=AxisType.Secondary)
        s.IsVisibleInLegend = False
        Dim color As Color = GetGraphLineColor(key:=legendText)
        sgLegend.CustomItems.Add(item:=New LegendItem(name:=legendText,
                                                      color:=color,
                                                      image:=EmptyString))
        Return s
    End Function

    ''' <summary>
    '''  Creates a series for displaying "Suspend" events in a chart.
    '''  This method initializes a <see cref="Series"/> specifically for
    '''  representing insulin suspension data,
    '''  configures its appearance, and adds a corresponding legend item
    '''  to the provided <paramref name="basalLegend"/>.
    ''' </summary>
    ''' <param name="basalLegend">
    '''  The <see cref="Legend"/> to which the "Suspend" legend item will be added.
    ''' </param>
    ''' <returns>
    '''  A <see cref="Series"/> object configured for displaying suspend events in the chart.
    ''' </returns>
    Friend Function CreateSeriesSuspend(basalLegend As Legend) As Series
        Const legendText As String = "Suspend"
        Dim s As Series = CreateSeriesBase(name:=SuspendSeriesName,
                                           legendText,
                                           borderWidth:=1,
                                           yAxisType:=AxisType.Primary)
        s.IsVisibleInLegend = False
        Dim color As Color = Color.FromArgb(alpha:=128,
                                            baseColor:=Color.Red)
        Dim item As New LegendItem(name:=legendText,
                                   color,
                                   image:=EmptyString)
        basalLegend.CustomItems.Add(item)
        With s.EmptyPointStyle
            .BorderWidth = 4
            .Color = Color.Transparent
        End With
        Return s
    End Function

    ''' <summary>
    '''  Creates a series for displaying "Suspend" events in a chart.
    '''  This method initializes a <see cref="Series"/> specifically for
    '''  representing insulin suspension data,
    '''  configures its appearance, and adds a corresponding legend item
    '''  to the provided <paramref name="basalLegend"/>.
    ''' </summary>
    ''' <param name="basalLegend">
    '''  The <see cref="Legend"/> to which the "Suspend" legend item will be added.
    ''' </param>
    ''' <returns>
    '''  A <see cref="Series"/> object configured for displaying temp target events in the chart.
    ''' </returns>
    Friend Function CreateSeriesTempTarget(tempLegend As Legend) As Series
        Dim s As Series = CreateSeriesBase(name:=TempTargetSeriesName,
                                           legendText:="Temp Target",
                                           borderWidth:=6,
                                           yAxisType:=AxisType.Primary)

        With s
            .IsXValueIndexed = False
            .MarkerStyle = MarkerStyle.None
            .EmptyPointStyle.Color = Color.Transparent
            .EmptyPointStyle.MarkerStyle = MarkerStyle.None
        End With

        s.IsVisibleInLegend = False
        Dim item As New LegendItem(name:="Temp Target",
                                   color:=GetGraphLineColor(key:="Temp Target"),
                                   image:=EmptyString)
        tempLegend.CustomItems.Add(item)
        With s.EmptyPointStyle
            .BorderWidth = 4
            .Color = Color.Transparent
        End With
        Return s
    End Function

    ''' <summary>
    '''  Creates a series for displaying time change values in a chart.
    '''  This method is used to initialize a series specifically for time change data.
    ''' </summary>
    ''' <param name="basalLegend">The legend associated with the time change series.</param>
    ''' <returns>A Series object configured for time change values.</returns>
    Friend Function CreateSeriesTimeChange(basalLegend As Legend) As Series
        Const legendText As String = "Time Change"
        Dim s As Series = CreateSeriesBase(name:=TimeChangeSeriesName,
                                           legendText,
                                           borderWidth:=1,
                                           yAxisType:=AxisType.Primary)

        s.IsVisibleInLegend = False
        Dim item As New LegendItem(name:=legendText,
                                   color:=GetGraphLineColor(key:=legendText),
                                   image:=EmptyString)
        basalLegend.CustomItems.Add(item)

        With s.EmptyPointStyle
            .BorderWidth = 4
            .Color = Color.Transparent
        End With
        Return s
    End Function

    ''' <summary>
    '''  Creates a series for displaying markers in a chart without showing the legend.
    '''  This method is used to initialize a series specifically for markers data,
    '''  ensuring it does not appear in the legend.
    ''' </summary>
    ''' <param name="YAxisType">The Y-axis type for the series.</param>
    ''' <returns>A Series object configured for markers without visible legend.</returns>
    Friend Function CreateSeriesWithoutVisibleLegend(YAxisType As AxisType) As Series
        Dim s As New Series(name:=MarkerSeriesName) With {
            .BorderColor = Color.Transparent,
            .BorderWidth = 1,
            .ChartArea = NameOf(ChartArea),
            .ChartType = SeriesChartType.Point,
            .Color = Color.HotPink,
            .IsVisibleInLegend = False,
            .MarkerSize = 15,
            .XValueType = ChartValueType.DateTime,
            .YAxisType = YAxisType}
        s.SmartLabelStyle.Enabled = False
        s.SmartLabelStyle.CalloutLineWidth = 1
        s.SmartLabelStyle.CalloutStyle = LabelCalloutStyle.Box
        s.SmartLabelStyle.IsMarkerOverlappingAllowed = False
        s.SmartLabelStyle.IsOverlappedHidden = False

        With s.EmptyPointStyle
            .BorderWidth = 4
            .Color = Color.Transparent
        End With

        Return s
    End Function

    ''' <summary>
    '''  Creates a title for a chart with specific properties.
    '''  This method is used to initialize a title for the chart,
    '''  including text, font, and color.
    ''' </summary>
    ''' <param name="chartTitle">The text of the chart title.</param>
    ''' <param name="name">The name of the title.</param>
    ''' <param name="foreColor">
    '''  The foreground color of the title text, if White change to Gray
    ''' </param>
    ''' <returns>A Title object configured with the specified properties.</returns>
    Friend Function CreateTitle(chartTitle As String,
                                name As String,
                                foreColor As Color) As Title

        Return New Title With {
            .BackColor = foreColor.ContrastingColor(),
            .Font = New Font(FamilyName, emSize:=14.0F, style:=FontStyle.Bold),
            .ForeColor = If(foreColor = Color.White,
                            Color.Gray,
                            foreColor),
            .Name = name,
            .ShadowColor = Color.FromArgb(alpha:=32, baseColor:=Color.Black),
            .ShadowOffset = 3,
            .Text = chartTitle}
    End Function

    ''' <summary>
    '''  Finds the index of a legend item with the specified name in a
    '''  collection of custom legend items.
    '''  This method iterates through the collection and returns the index
    '''  of the first item whose Name property matches <paramref name="legendString"/>.
    '''  If no matching item is found, the method returns -1.
    ''' </summary>
    ''' <param name="customItems">
    '''  The <see cref="LegendItemsCollection"/> to search for the legend item.
    ''' </param>
    ''' <param name="legendString">The name of the legend item to find.</param>
    ''' <returns>
    '''  The zero-based index of the legend item if found; otherwise, <see langword="-1"/>.
    ''' </returns>
    <Extension>
    Friend Function IndexOfLabel(customItems As LegendItemsCollection,
                                 legendString As String) As Integer

        For Each item As IndexClass(Of LegendItem) In customItems.WithIndex
            If item.Value.Name = legendString Then
                Return item.Index
            End If
        Next
        Debugger.Break()
        Return -1
    End Function

    ''' <summary>
    '''  Shows or hides a legend item in the active insulin chart, home chart,
    '''  and treatment markers chart.
    '''  This method updates the visibility of a specific legend item based
    '''  on the provided parameters.
    ''' </summary>
    ''' <param name="showLegend">
    '''  A boolean indicating whether to show (<see langword="True"/>)
    '''  or hide (<see langword="False"/>) the legend item.
    ''' </param>
    ''' <param name="legendString">
    '''  The name of the legend item to show or hide.
    ''' </param>
    ''' <param name="activeInsulinChartLegend">
    '''  The legend of the active insulin chart where the item will be shown or hidden.
    ''' </param>
    ''' <param name="homeChartLegend">
    '''  The legend of the home chart where the item will be shown or hidden.
    ''' </param>
    ''' <param name="treatmentMarkersChartLegend">
    '''  The legend of the treatment markers chart where the item will be shown or hidden.
    ''' </param>
    Friend Sub ShowHideLegendItem(showLegend As Boolean,
                                  legendString As String,
                                  activeInsulinChartLegend As Legend,
                                  homeChartLegend As Legend,
                                  treatmentMarkersChartLegend As Legend)

        Dim i As Integer = activeInsulinChartLegend.CustomItems.IndexOfLabel(legendString)
        If i < 0 Then
            ' Legend item not found, nothing to do
            Return
        End If
        If activeInsulinChartLegend.CustomItems(index:=i).Enabled <> showLegend Then
            activeInsulinChartLegend.CustomItems(index:=i).Enabled = showLegend
        End If
        i = homeChartLegend.CustomItems.IndexOfLabel(legendString)
        If homeChartLegend.CustomItems(index:=i).Enabled <> showLegend Then
            homeChartLegend.CustomItems(index:=i).Enabled = showLegend
        End If
        i = treatmentMarkersChartLegend.CustomItems.IndexOfLabel(legendString)
        If treatmentMarkersChartLegend.CustomItems(index:=i).Enabled <> showLegend Then
            treatmentMarkersChartLegend.CustomItems(index:=i).Enabled = showLegend
        End If
    End Sub

    ''' <summary>
    '''  Updates the X-axis of a chart area for sensor glucose (SG) data.
    '''  This method adjusts the X-axis properties based on the current SG records
    '''  and the pump's current time.
    ''' </summary>
    ''' <param name="c">The ChartArea to update.</param>
    ''' <remarks>This method sets the interval, grid lines, and maximum/minimum values
    ''' for the X-axis.</remarks>
    <Extension>
    Friend Sub UpdateChartAreaSgAxisX(c As ChartArea)
        With c
            With .AxisX
                .Interval = 2
                .IntervalOffset = 0
                .IntervalType = DateTimeIntervalType.Hours
                With .MajorGrid
                    .Interval = 1
                    .IntervalOffsetType = DateTimeIntervalType.Hours
                    .IntervalType = DateTimeIntervalType.Hours
                End With
                If SgRecords.Count = 0 Then
                    c.AxisX.Maximum = New OADate(asDate:=LocalPumpTime)
                    c.AxisX.Minimum = New OADate(asDate:=LocalPumpTime.AddDays(value:=-1))
                Else
                    Dim func As Func(Of SG, SG, SG) =
                        Function(i1 As SG, i2 As SG) As SG
                            Return If(i1.GetOaDateTime() > i2.GetOaDateTime(),
                                      i1,
                                      i2)
                        End Function

                    c.AxisX.Maximum = SgRecords.Aggregate(func).GetOaDateTime()
                    func = Function(i1 As SG, i2 As SG) As SG
                               Return If(i1.GetOaDateTime() < i2.GetOaDateTime(),
                                         i1,
                                         i2)
                           End Function
                    c.AxisX.Minimum = SgRecords.Aggregate(func).GetOaDateTime()
                End If
            End With
        End With
    End Sub

End Module
