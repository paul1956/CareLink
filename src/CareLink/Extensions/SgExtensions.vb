' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Globalization
Imports System.Runtime.CompilerServices
Imports System.Text.Json

''' <summary>
'''  Provides extension methods for working with sensor glucose (SG) values.
''' </summary>
''' <remarks>
'''  The extensions in this module provide consistent formatting and filtering
'''  logic for SG values across the application. They take into account the
'''  application's unit settings (via <see cref="NativeMmolL"/> and
'''  <see cref="MmolLUnitsDivisor"/>) and reuse existing helpers such as
'''  <see cref="Single.Parse"/> and <see cref="RoundToSingle"/>.
''' </remarks>
Friend Module SgExtensions

    ''' <summary>
    '''  Converts a <see cref="JsonElement"/> to a string representation of the value,
    '''  scaled according to the current <see cref="NativeMmolL"/> setting.
    ''' </summary>
    ''' <param name="item">
    '''  The <see cref="JsonElement"/> that contains the numeric value or a string representation of a number.
    ''' </param>
    ''' <returns>
    '''  A culture-aware string representation of the parsed and scaled SG value.
    '''  If <paramref name="item"/> is <c>null</c>, <see cref="JsonValueKind.Null"/>,
    '''  or <see cref="JsonValueKind.Undefined"/>, an empty string is returned.
    ''' </returns>
    ''' <remarks>
    '''  - When <see cref="NativeMmolL"/> is enabled, the returned value is converted
    '''    to mmol/L using <see cref="MmolLUnitsDivisor"/> and rounded to one decimal place
    '''    by <see cref="RoundToSingle"/>.
    '''  - If <paramref name="item"/> has an unexpected <see cref="JsonValueKind"/>, the code
    '''    triggers a debugger break (via  <see cref="Debugger.Break"/>) in debug builds; such cases indicate
    '''    a programming error or malformed JSON and should be investigated.
    ''' </remarks>
    ''' <exception cref="FormatException">Thrown when a string value cannot be parsed to a Single.</exception>
    ''' <exception cref="OverflowException">Thrown when a numeric value is outside the range of a Single.</exception>
    <Extension>
    Private Function ScaleSg(item As JsonElement) As String
        Dim itemAsSingle As Single
        Dim provider As CultureInfo = CultureInfo.CurrentUICulture
        Select Case item.ValueKind
            Case JsonValueKind.String
                itemAsSingle = Single.Parse(s:=item.GetString(), provider)
            Case JsonValueKind.Null
                Return String.Empty
            Case JsonValueKind.Undefined
                Return String.Empty
            Case JsonValueKind.Number
                itemAsSingle = item.GetSingle
            Case Else
                Debugger.Break()
        End Select
        Return If(itemAsSingle = 0,
                  "NaN",
                  itemAsSingle.ScaleSgStr())
    End Function

    ''' <summary>
    '''  Counts the number of <see cref="SG"/> records whose SG value, when expressed as mg/dL,
    '''  falls within the inclusive range [<see cref="My.Settings.TiTrLowThreshold"/>, 140].
    ''' </summary>
    ''' <param name="sgList">
    '''  An <see cref="IEnumerable(Of SG)"/> to evaluate. If <c>Nothing</c>, the method returns 0.
    ''' </param>
    ''' <returns>
    '''  The count of SG records that:
    '''  - have a valid SG value (as determined by <c>entry.sg.IsSgRecordValid</c>), and
    '''  - whose mg/dL equivalent is greater than or equal to <see cref="My.Settings.TiTrLowThreshold"/>
    '''    and less than or equal to 140.0.
    ''' </returns>
    ''' <remarks>
    '''  - The method ignores SG values that are not valid (for example, <see cref="Single.NaN"/>).
    '''  - The low threshold is read from application settings: <c>My.Settings.TiTrLowThreshold</c>.
    '''  - The upper threshold is fixed at 140 mg/dL by design.
    '''  - This method performs a simple linear scan of <paramref name="sgList"/>; for large sequences
    '''    consider providing an already-filtered or materialized list to avoid repeated enumeration.
    ''' </remarks>
    <Extension>
    Friend Function CountSgInTightRange(sgList As IEnumerable(Of SG)) As Integer
        If sgList Is Nothing Then
            Return 0
        End If

        Dim lowThreshold As Double = My.Settings.TiTrLowThreshold
        Dim highThreshold As Double = 140.0
        Dim result As Integer = 0

        For Each sg As SG In sgList
            Dim sgValue As Single = sg.Sg
            If sgValue.IsSgValid Then
                Dim mgdL As Double = sg.SgMgdL
                If mgdL >= lowThreshold AndAlso mgdL <= highThreshold Then
                    result += 1
                End If
            End If
        Next

        Return result
    End Function

    ''' <summary>
    '''  Formats an SG reading in mg/dL using the selected units and UI culture.
    ''' </summary>
    ''' <param name="sgMgdL">The sensor glucose reading in mg/dL.</param>
    ''' <returns>The formatted reading in the selected units.</returns>
    ''' <remarks>
    '''  <para>
    '''   This method formats the supplied value without checking whether it is a valid reading.
    '''   Zero is formatted as a number, and <see cref="Single.NaN"/> as the culture's NaN symbol.
    '''   Callers should use <see cref="IsSgInvalid"/> when missing readings must be ignored or hidden.
    '''  </para>
    ''' </remarks>
    ''' <exception cref="InvalidOperationException">
    '''  Patient data or recognized glucose units are unavailable.
    ''' </exception>
    <Extension>
    Friend Function ToNativeSgString(sgMgdL As Single) As String
        Return sgMgdL.ScaleSg().ToString(format:=GetSgFormat(NativeMmolL),
                                         provider:=CultureInfo.CurrentUICulture)
    End Function

    ''' <summary>
    '''  Creates normalized SG records from the patient data records.
    ''' </summary>
    ''' <param name="sourceRecords">The patient SG records to convert.</param>
    ''' <returns>A normalized list of <see cref="SG"/> objects.</returns>
    <Extension>
    Friend Function ToSgList(sourceRecords As List(Of SG)) As List(Of SG)
        Dim sGs As New List(Of SG)
        Dim yesterday As Date = PatientData.LastConduitUpdateServerDateTime.Epoch2PumpDateTime - Eleven55PmSpan

        ' Build list first
        Dim count As Integer = 0
        For index As Integer = 0 To sourceRecords.Count - 1
            Dim sourceRecord As SG = sourceRecords(index)
            If index > 0 OrElse sourceRecord.IsValid() Then
                Dim item As New SG With {
                    .Sg = sourceRecord.Sg.RoundSg(),
                    .SensorState = If(sourceRecord.SensorState, ""),
                    .TimestampAsString = If(sourceRecord.TimestampAsString, Date.MinValue.ToString()),
                    .TimeChange = sourceRecord.TimeChange,
                    .IsBackfill = sourceRecord.IsBackfill,
                    .Kind = If(sourceRecord.Kind, ""),
                    .RecordNumber = count + 1,
                    .Version = sourceRecord.Version}
                sGs.Add(item)
                count += 1
            End If
        Next

        ' Do NOT sort by Timestamp directly because New Date (default) is the minimum
        ' and would move placeholder records to the beginning. Instead detect if the
        ' feed is in reverse chronological order (newest->oldest) and only flip the
        ' entire list in that case. Otherwise keep the incoming record order.

        ' Collect real timestamps (skip New Date placeholders) in their current record order
        Dim realTimestamps As New List(Of Date)
        For Each sg As SG In sGs
            If Not sg.Timestamp.Equals(value:=New Date) Then
                realTimestamps.Add(item:=sg.Timestamp)
            End If
        Next

        Dim needReverse As Boolean = False
        If realTimestamps.Count >= 2 Then
            Dim ascending As Boolean = True
            Dim descending As Boolean = True
            For index As Integer = 1 To realTimestamps.Count - 1
                If realTimestamps(index) > realTimestamps(index:=index - 1) Then
                    descending = False
                End If
                If realTimestamps(index) < realTimestamps(index:=index - 1) Then
                    ascending = False
                End If
            Next
            ' If timestamps are descending (newest->oldest) and not ascending, reverse list
            needReverse = descending AndAlso Not ascending
        End If

        If needReverse Then
            sGs.Reverse()
        End If

        ' Fill any placeholder timestamps (New Date) using a running base time.
        ' Walk the (possibly reversed) list from start->end and assign times incrementally.
        Dim lastKnown As New Date
        For index As Integer = 0 To sGs.Count - 1
            If sGs(index).Timestamp.Equals(value:=New Date) Then
                If lastKnown.Equals(value:=New Date) Then
                    lastKnown = yesterday.RoundDownToMinute()
                    sGs(index).TimestampAsString = lastKnown.ToStringExact()
                Else
                    lastKnown += FiveMinuteSpan
                    sGs(index).TimestampAsString = lastKnown.ToStringExact()
                End If
            Else
                ' We have a real timestamp; remember it as the last known time for subsequent fillers
                lastKnown = sGs(index).Timestamp
            End If
        Next

        Return sGs
    End Function

    ''' <summary>
    '''  Retrieves all valid <see cref="SG"/> records from the global list.
    ''' </summary>
    ''' <returns>
    '''  An <see cref="IEnumerable(Of SG)"/> that yields only records for which
    '''  <c>entry.IsValid()</c> is <see langword="True"/>.
    ''' </returns>
    ''' <remarks>
    ''' - This method references the module-level/global collection <see cref="SgRecords"/>.
    ''' - The returned sequence is lazily evaluated; calling code should be aware that
    '''   the underlying collection may change between enumeration calls.
    ''' </remarks>
    Public Function GetValidSgRecords() As IEnumerable(Of SG)
        Dim predicate As Func(Of SG, Boolean) =
            Function(entry As SG) As Boolean
                Return entry.IsValid()
            End Function

        Return SgRecords.Where(predicate)
    End Function

    ''' <summary>
    '''  Parses a string to a <see cref="Single"/> and returns a scaled representation
    ''' </summary>
    ''' <param name="value">A string containing a numeric representation of the SG value.</param>
    ''' <returns>
    '''  The scaled representation of the parsed value.
    '''  If parsing fails, <see cref="ParseSingle"/> may throw a <see cref="FormatException"/>
    '''  or <see cref="OverflowException"/>.
    ''' </returns>
    ''' <exception cref="FormatException">If <paramref name="value"/> is not a valid number.</exception>
    ''' <exception cref="OverflowException">
    '''  If <paramref name="value"/> represents a number outside the range of <see cref="Single"/>.
    ''' </exception>
    <Extension>
    Public Function ScaleSg(value As Single) As Single
        Dim result As Single = value
        If NativeMmolL Then
            result = (value / MmolLUnitsDivisor).RoundSg()
        End If
        Return result
    End Function

    ''' <summary>
    '''  Converts the value portion of a <see cref="KeyValuePair(Of String, JsonElement)"/> into
    '''  a scaled SG string using the same rules as <see cref="ScaleSg(JsonElement)"/>.
    ''' </summary>
    ''' <param name="item">A key/value pair whose value is expected to be a <see cref="JsonElement"/>.</param>
    ''' <returns>A scaled, culture-aware string representation of the value.</returns>
    ''' <remarks>
    '''  The method casts <c>item.Value</c> to <see cref="JsonElement"/> and
    '''  forwards to <see cref="ScaleSg(JsonElement)"/>.
    ''' </remarks>
    <Extension>
    Public Function ScaleSg(item As KeyValuePair(Of String, JsonElement)) As String
        Return item.Value.ScaleSg()
    End Function

    ''' <summary>
    '''  Parses a string to a <see cref="Single"/> and returns a scaled string representation
    '''  according to application unit settings.
    ''' </summary>
    ''' <param name="value">A string containing a numeric representation of the SG value.</param>
    ''' <returns>
    '''  The scaled and formatted string representation of the parsed value.
    '''  If parsing fails, <see cref="ParseSingle"/> may throw a <see cref="FormatException"/>
    '''  or <see cref="OverflowException"/>.
    ''' </returns>
    ''' <exception cref="FormatException">If <paramref name="value"/> is not a valid number.</exception>
    ''' <exception cref="OverflowException">
    '''  If <paramref name="value"/> represents a number outside the range of <see cref="Single"/>.
    ''' </exception>
    <Extension>
    Public Function ScaleSg(value As String) As String
        Return value.ParseSingle().RoundSg().ScaleSgStr()
    End Function

    ''' <summary>
    '''  Converts a <see cref="Single"/> SG value to a localized string, applying unit conversion
    '''  when the application is configured to use mmol/L.
    ''' </summary>
    ''' <param name="value">
    '''  The raw SG value (assumed to be in mg/dL units unless <see cref="NativeMmolL"/> is <c>True</c>).
    ''' </param>
    ''' <returns>
    '''  A culture-aware string representation of the value. When <see cref="NativeMmolL"/> is <c>True</c>,
    '''  the numeric value is divided by <see cref="MmolLUnitsDivisor"/> and rounded to one decimal place.
    ''' </returns>
    <Extension>
    Public Function ScaleSgStr(value As Single) As String
        Dim result As Single = value.ScaleSg()
        Dim provider As CultureInfo = CultureInfo.CurrentUICulture
        Return result.ToString(provider)
    End Function

End Module
