' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Drawing
Imports System.Runtime.ExceptionServices
Imports System.Threading
Imports System.Windows.Forms
Imports System.Windows.Forms.DataVisualization.Charting
Imports CareLink
Imports FluentAssertions
Imports Xunit

<Collection("Sequential")>
Public Class ChartLifecycleTests

    <Fact>
    Public Sub ChartConfiguration_ReusesChartsAndRebuildsForUnitChanges()
        Dim failure As Exception = Nothing
        Dim start As ThreadStart =
            Sub()
                Dim units As New TestNativeUnitsScope()
                Dim previousMaxBasal As Double = MaxBasalPerDose
                Dim previousTreatmentRow As Single = TreatmentInsulinRow
                Dim previousSgRecords As List(Of SG) = SgRecords
                Dim previousColor As KnownColor = GraphColorDictionary(key:="SG Series")
                Try
                    MaxBasalPerDose = 0
                    Using owner As New Form1()
                        Try
                            Dim attachedSeriesCount As Integer = -1
                            Dim attachedLegendCount As Integer = -1
                            AddHandler owner.SplitContainer3.Panel1.ControlAdded,
                                Sub(sender As Object, e As ControlEventArgs)
                                    Dim chart As Chart = TryCast(e.Control, Chart)
                                    If chart IsNot Nothing Then
                                        attachedSeriesCount = chart.Series.Count
                                        attachedLegendCount = chart.Legends.Count
                                    End If
                                End Sub

                            owner.EnsureChartConfiguration(forceRebuild:=False)
                            Dim summary As Chart = owner.SplitContainer3.Panel1.Controls.OfType(Of Chart)() _
                                                                                        .Single()
                            Dim active As Chart = owner.SplitContainer1.Panel2.Controls.OfType(Of Chart)() _
                                                                                        .Single()
                            Dim treatment As Chart = owner.TabPage03TreatmentDetails.Controls.OfType(Of Chart)() _
                                                                                        .Single()
                            Dim legend As Legend = owner._summaryChartLegend
                            Dim activeLegend As Legend = owner._activeInsulinChartLegend
                            Dim treatmentLegend As Legend = owner._treatmentMarkersChartLegend
                            Dim series As Series = summary.Series(index:=0)

                            attachedSeriesCount.Should().BeGreaterThan(expected:=0)
                            attachedLegendCount.Should().Be(expected:=1)
                            series.Points.AddXY(xValue:=1, yValue:=2)
                            owner.EnsureChartConfiguration(forceRebuild:=False)
                            owner.SplitContainer3.Panel1.Controls.OfType(Of Chart)() _
                                                                 .Single() _
                                                                 .Should() _
                                                                 .BeSameAs(expected:=summary)
                            owner.SplitContainer1.Panel2.Controls.OfType(Of Chart)() _
                                                                 .Single() _
                                                                 .Should() _
                                                                 .BeSameAs(expected:=active)
                            owner.TabPage03TreatmentDetails.Controls.OfType(Of Chart)() _
                                                                 .Single() _
                                                                 .Should() _
                                                                 .BeSameAs(expected:=treatment)
                            owner._summaryChartLegend.Should().BeSameAs(expected:=legend)
                            owner._activeInsulinChartLegend.Should().BeSameAs(expected:=activeLegend)
                            owner._treatmentMarkersChartLegend.Should().BeSameAs(expected:=treatmentLegend)
                            summary.Series(index:=0).Should().BeSameAs(expected:=series)
                            series.Points.Count.Should().Be(expected:=1)

                            Dim area As ChartArea = summary.ChartAreas(name:=NameOf(ChartArea))
                            Dim yMinimum As Double = area.AxisY2.Minimum
                            Dim yMaximum As Double = area.AxisY2.Maximum
                            SgRecords = New List(Of SG) From {
                                New SG With {.TimestampAsString = "2026-12-01T10:00:00"},
                                New SG With {.TimestampAsString = "2026-12-02T10:00:00"}}
                            area.AxisX.IntervalOffset = 30
                            area.UpdateChartAreaSgAxisX()
                            Dim oldMinimum As Double = area.AxisX.Minimum
                            Dim oldMaximum As Double = area.AxisX.Maximum
                            area.AxisX.IntervalOffset.Should().Be(expected:=0)
                            SgRecords(index:=0).TimestampAsString = "2026-12-01T10:05:00"
                            SgRecords(index:=1).TimestampAsString = "2026-12-02T10:05:00"
                            area.UpdateChartAreaSgAxisX()
                            area.AxisX.Minimum.Should().BeApproximately(expectedValue:=oldMinimum + (5.0 / 1440),
                                                                        precision:=0.00000001)
                            area.AxisX.Maximum.Should().BeApproximately(expectedValue:=oldMaximum + (5.0 / 1440),
                                                                        precision:=0.00000001)
                            area.AxisY2.Minimum.Should().Be(expected:=yMinimum)
                            area.AxisY2.Maximum.Should().Be(expected:=yMaximum)

                            TestNativeUnitsScope.SetUnits(asMmolL:=True)
                            owner.EnsureChartConfiguration(forceRebuild:=False)
                            Dim updated As Chart = owner.SplitContainer3.Panel1.Controls.OfType(Of Chart)() _
                                                                                        .Single()
                            updated.Should().NotBeSameAs(unexpected:=summary)
                            updated.ChartAreas(name:=NameOf(ChartArea)).AxisY2.Maximum.
                                                                               Should().
                                                                               Be(expected:=GetYMaxNativeMmolL())

                            Dim changedColor As KnownColor =
                                If(previousColor = KnownColor.Red,
                                   KnownColor.Blue,
                                   KnownColor.Red)
                            GraphColorDictionary(key:="SG Series") = changedColor
                            owner.EnsureChartConfiguration(forceRebuild:=False)
                            Dim recolored As Chart = owner.SplitContainer3.Panel1.Controls.OfType(Of Chart)() _
                                                                                          .Single()
                            recolored.Should().NotBeSameAs(unexpected:=updated)
                            recolored.Series(name:=SgSeriesName).Color.ToKnownColor().
                                                                       Should().
                                                                       Be(expected:=changedColor)

                            Dim oldCharts As Chart() = {
                                recolored,
                                owner.SplitContainer1.Panel2.Controls.OfType(Of Chart)().Single(),
                                owner.TabPage03TreatmentDetails.Controls.OfType(Of Chart)().Single()}
                            Dim oldCallouts As New List(Of Annotation)
                            For Each chart As Chart In oldCharts
                                Dim point As New DataPoint(xValue:=1, yValue:=2)
                                chart.Series(name:=SgSeriesName).Points.Add(point)
                                chart.SetupCallout(currentDataPoint:=point, text:="Old patient marker")
                                oldCallouts.Add(chart.Annotations(index:=0))
                                chart.Annotations.Add(New CalloutAnnotation With {.Text = "Old patient note"})
                            Next

                            owner.EnsureChartConfiguration(forceRebuild:=True)
                            Dim newCharts As Chart() = {
                                owner.SplitContainer3.Panel1.Controls.OfType(Of Chart)().Single(),
                                owner.SplitContainer1.Panel2.Controls.OfType(Of Chart)().Single(),
                                owner.TabPage03TreatmentDetails.Controls.OfType(Of Chart)().Single()}
                            For index As Integer = 0 To newCharts.Length - 1
                                Dim chart As Chart = newCharts(index)
                                chart.Should().NotBeSameAs(unexpected:=oldCharts(index))
                                chart.Annotations.Should().ContainSingle()
                                Dim callout As CalloutAnnotation = DirectCast(chart.Annotations(index:=0), CalloutAnnotation)
                                callout.Should().NotBeSameAs(unexpected:=oldCallouts(index))
                                callout.Visible.Should().BeFalse()
                                callout.AnchorDataPoint.Should().BeNull()
                                callout.Text.Should().BeNullOrEmpty()

                                Dim dataPoint As New DataPoint(xValue:=3, yValue:=4)
                                chart.Series(name:=SgSeriesName).Points.Add(dataPoint)
                                chart.SetupCallout(currentDataPoint:=dataPoint, text:="New patient marker")
                                callout.AnchorDataPoint.Should().BeSameAs(expected:=dataPoint)
                                callout.Text.Should().Be(expected:="New patient marker")
                                callout.Visible.Should().BeTrue()
                                chart.Size = New Size(width:=640, height:=300)
                                Using image As New Bitmap(width:=chart.Width, height:=chart.Height)
                                    chart.DrawToBitmap(image, New Rectangle(Point.Empty, chart.Size))
                                End Using
                            Next
                        Finally
                            For Each chart As Chart In New Chart() {
                                owner.SplitContainer3.Panel1.Controls.OfType(Of Chart)().SingleOrDefault(),
                                owner.SplitContainer1.Panel2.Controls.OfType(Of Chart)().SingleOrDefault(),
                                owner.TabPage03TreatmentDetails.Controls.OfType(Of Chart)().SingleOrDefault()}
                                chart?.Annotations.Clear()
                            Next
                        End Try
                    End Using
                Catch ex As Exception
                    failure = ex
                Finally
                    units.Dispose()
                    MaxBasalPerDose = previousMaxBasal
                    TreatmentInsulinRow = previousTreatmentRow
                    SgRecords = previousSgRecords
                    GraphColorDictionary(key:="SG Series") = previousColor
                End Try
            End Sub

        Dim thread As New Thread(start)
        thread.SetApartmentState(state:=ApartmentState.STA)
        thread.Start()
        thread.Join()
        If failure IsNot Nothing Then
            ExceptionDispatchInfo.Capture(source:=failure).Throw()
        End If
    End Sub

End Class
