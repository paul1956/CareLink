' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Friend Module TimeInRangeHelpers

    Friend Function CalculateTirCompliance(readings As IEnumerable(Of SG)) As TirCompliance
        Dim lowDeviations As Double = 0
        Dim highDeviations As Double = 0
        Dim belowCount As Integer = 0
        Dim aboveCount As Integer = 0
        Dim totalCount As Integer = 0
        Dim lowLimit As Single = GetTirLowLimit(asMmolL:=False)
        Dim highLimit As Single = GetTirHighLimit(asMmolL:=False)

        For Each reading As SG In readings
            Dim value As Single = reading.Sg
            If reading.Sg.IsSgInvalid Then
                Continue For
            End If

            totalCount += 1
            If value < lowLimit Then
                belowCount += 1
                lowDeviations += (lowLimit - value) ^ 2
            ElseIf value > highLimit Then
                aboveCount += 1
                highDeviations += (value - highLimit) ^ 2
            End If
        Next

        ' In-range readings count toward both scores; out-of-range readings count only toward their own side.
        Return New TirCompliance(lowDeviations,
                                 lowCount:=totalCount - aboveCount,
                                 highDeviations,
                                 highCount:=totalCount - belowCount,
                                 totalCount)
    End Function

    ''' <summary>
    '''  Gets the Time In Range (TIR) as a tuple of unsigned integer and string.
    ''' </summary>
    ''' <param name="tight">
    '''  Optional. If <see langword="True"/>, calculates TIR based on tight range;
    '''  otherwise, uses the standard TIR.
    ''' </param>
    ''' <returns>
    '''  A <see cref="tuple"/> containing the TIR as an unsigned integer
    '''  and its string representation.
    ''' </returns>
    Friend Function GetTIR(Optional tight As Boolean = False) As (Percent As UInteger, AsString As String)
        If tight Then
            If SgRecords Is Nothing Then
                Return (0, "  ???")
            End If

            Dim validSgCount As Integer = GetValidSgRecords().Count()
            If validSgCount = 0 Then
                Return (0, "  ???")
            End If
            Dim inTightRangeCount As Integer = SgRecords.CountSgInTightRange()
            Dim percentInTightRange As UInteger = CUInt(inTightRangeCount / validSgCount * 100)
            Return (percentInTightRange, percentInTightRange.ToString())
        End If

        Dim timeInRange As Integer = PatientData.TimeInRange
        Return If(timeInRange > 0,
                  (CUInt(timeInRange), timeInRange.ToString()),
                  (0UI, "  ???"))
    End Function

    ''' <summary>
    '''  Gets the high limit for Time In Range (TIR), based on <see cref="NativeMmolL"/>,
    '''  optionally user can control units by specifying <paramref name="asMmolL"/>
    ''' </summary>
    ''' <param name="asMmolL">
    '''  Optional. If <see langword="True"/>, returns value as mmol/L;
    '''  otherwise, as mg/dL.
    '''  If not specified, uses <see cref="NativeMmolL"/>.
    ''' </param>
    ''' <returns>
    '''  The high limit for TIR.
    ''' </returns>
    Friend Function GetTirHighLimit(Optional asMmolL As Boolean? = Nothing) As Single
        Return If(If(asMmolL, NativeMmolL),
                  MmolL10TirHigh,
                  MmDl180TirHigh)
    End Function

    ''' <summary>
    '''  Gets the high limit for TIR with units as a formatted string.
    ''' </summary>
    ''' <returns>
    '''  The high limit for TIR in the selected units.
    ''' </returns>
    Friend Function GetTirHighLimitWithUnits() As String
        Return $"{GetTirHighLimit()} {BgUnits}".Replace(oldValue:=CareLinkDecimalSeparator, newValue:=DecimalSeparator)
    End Function

    ''' <summary>
    '''  Gets the low limit for Time In Range (TIR), optionally as mmol/L.
    ''' </summary>
    ''' <param name="asMmolL">
    '''  Optional. If <see langword="True"/>, returns value as mmol/L;
    '''  otherwise, as mg/dL.
    '''  If not specified, uses <see cref="NativeMmolL"/>.
    ''' </param>
    ''' <returns>
    '''  The low limit for TIR.
    ''' </returns>
    Friend Function GetTirLowLimit(Optional asMmolL As Boolean? = Nothing) As Single
        Return If(If(asMmolL, NativeMmolL),
                  MmolL3_9TirLow,
                  MmDl70TirLow)
    End Function

    ''' <summary>
    '''  Gets the low limit for TIR with units as a formatted string.
    ''' </summary>
    ''' <returns>
    '''  The low limit for TIR with units.
    ''' </returns>
    Friend Function GetTirLowLimitWithUnits() As String
        Return $"{GetTirLowLimit()} {BgUnits}".Replace(oldValue:=CareLinkDecimalSeparator, newValue:=DecimalSeparator)
    End Function

    Friend Structure TirCompliance

        Friend Sub New(lowDeviations As Double,
                       lowCount As Integer,
                       highDeviations As Double,
                       highCount As Integer,
                       totalCount As Integer)
            Me.LowDeviations = lowDeviations
            Me.LowCount = lowCount
            Me.HighDeviations = highDeviations
            Me.HighCount = highCount
            Me.TotalCount = totalCount
        End Sub

        Friend ReadOnly Property HighCount As Integer
        Friend ReadOnly Property HighDeviations As Double
        Friend ReadOnly Property LowCount As Integer
        Friend ReadOnly Property LowDeviations As Double
        Friend ReadOnly Property TotalCount As Integer

    End Structure

End Module
