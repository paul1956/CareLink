' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Globalization
Imports System.Reflection
Imports System.Runtime.CompilerServices
Imports System.Text.Json

''' <summary>
'''  Module containing helper methods for updating and
'''  processing data in <see cref="Form1"/>.
''' </summary>
''' <remarks>
'''  Provides utility functions for data transformation, file name generation,
'''  and summary record handling related to pump and sensor data in the application.
''' </remarks>
Friend Module Form1UpdateHelpers

    Friend ReadOnly s_basalTypes As IEnumerable(Of String) =
        {"AUTO_BASAL",
        "SAFE_BASAL"}

    ''' <summary>
    '''  Converts a date string to a formatted date string using the specified provider,
    '''  or returns an empty string if parsing fails.
    ''' </summary>
    ''' <param name="s">The date string to parse.</param>
    ''' <param name="key">The key associated with the date value.</param>
    ''' <param name="provider">
    '''  The format provider to use for formatting the date.
    ''' </param>
    ''' <returns>
    '''  The formatted date string if parsing succeeds;
    '''  otherwise, an empty string.
    ''' </returns>
    <Extension>
    Private Function CDateOrDefault(s As String,
                                    key As String,
                                    provider As IFormatProvider) As String

        Dim result As Date
        Return If(TryParseDate(s, key, result),
                  result.ToString(provider),
                  String.Empty)
    End Function

    ''' <summary>
    '''  Fills properties of a class from a row of a
    '''  <see cref="Dictionary(Of String, String)"/> where the propertyName
    '''  of the property matches the Key from that dictionary.
    '''  It does this for each row in the Dictionary, returning a class.
    ''' </summary>
    ''' <typeparam propertyName="T">The class type that is to be returned.</typeparam>
    ''' <param propertyName="Dictionary">Dictionary to fill from.</param>
    ''' <returns>
    '''  A list of <see langword="Class"/> types with its properties set to the data
    '''  from the matching columns from the <see cref="DataTable"/>.
    ''' </returns>
    <Extension>
    Private Function DictionaryToClass(Of T As {Class, New})(
            dic As Dictionary(Of String, String),
            recordNumber As Integer) As T

        If dic Is Nothing OrElse dic.Count = 0 Then
            Return New T
        End If

        Dim classType As Type = GetType(T)
        Dim propertyList As IList(Of PropertyInfo) = classType.GetProperties()

        ' Parameter class has no public properties.
        If propertyList.Count = 0 Then
            Return New T
        End If

        Dim columnNames As List(Of String) = dic.Keys.ToList()
        Dim obj As New T
        For Each row As KeyValuePair(Of String, String) In dic
            Const bindingAttr As BindingFlags = BindingFlags.IgnoreCase Or
                                                BindingFlags.Instance Or
                                                BindingFlags.Public

            Dim [property] As PropertyInfo = classType.GetProperty(name:=row.Key, bindingAttr)
            If [property] IsNot Nothing Then
                If [property].CanWrite Then ' Make sure property isn't read only
                    Try
                        Dim value As Object = Nothing
                        Select Case [property].PropertyType.Name
                            Case "DateTime"
                                SetDateProperty(obj, row, [property])
                                Continue For
                            Case NameOf([Single])
                                value = row.Value.ParseSingle()
                            Case NameOf([Double])
                                value = CDbl(row.Value.ParseSingle())
                            Case NameOf([Decimal])
                                value = CDec(row.Value.ParseSingle())
                            Case NameOf([Boolean]),
                                 NameOf([Int32]),
                                 NameOf([String])
                                value = Convert.ChangeType(
                                    row.Value,
                                    conversionType:=[property].PropertyType)
                            Case "Data"
                                Stop
                            Case Else
                                Throw GetUnreachableException(
                                    paramName:=[property].PropertyType.Name)
                        End Select

                        obj.GetType.GetProperty([property].Name) _
                                   .SetValue(obj, value, index:=Nothing)
                    Catch ex As Exception
                        Return New T
                    End Try
                End If
            Else
                Dim stackFrame As New StackFrame(skipFrames:=0, needFileInfo:=True)
                MsgBox(
                    heading:=$"'{row.Key}' is unknown Property",
                    prompt:=$"Please open a GitHub issue at {GitHubCareLinkUrl}issues",
                    buttonStyle:=MsgBoxStyle.OkOnly Or MsgBoxStyle.Exclamation,
                    title:=GetTitleFromStack(stackFrame))
            End If
        Next row

        obj.GetType.GetProperty(name:="RecordNumber")?.SetValue(obj, value:=recordNumber, index:=Nothing)
        Return obj
    End Function

    ''' <summary>
    '''  Converts a percentage value (as a string) representing time out of 24 hours
    '''  to a display string in hours and minutes.
    ''' </summary>
    ''' <param name="value">The percentage value as a string.</param>
    ''' <returns>
    '''  A string describing the time in hours and minutes out of the last 24 hours.
    ''' </returns>
    Private Function PercentOf24HoursToString(value As String) As String
        Dim d As Decimal = CDec(Convert.ToInt32(value) * 0.24)
        Dim hours As Integer = CInt(Math.Floor(d))
        Dim minutes As Integer = CInt(d.FractionalPart() * 60)
        Dim hoursText As String = hours.ToUnits(unit:="hour")
        Return If(d.FractionalPart().AlmostZero(),
                  $"{hoursText}, out of last 24 hours.",
                  $"{hoursText} and {minutes.ToUnits(unit:="minute")}, out of last 24 hours.")
    End Function

    ''' <summary>
    '''  Sets a <see cref="Date"/> property on an object by assigning the
    '''   string value to a corresponding property with an "AsString" suffix.
    ''' </summary>
    ''' <typeparam name="T">
    '''  The type of the object, which must be a class with a parameterless constructor.
    ''' </typeparam>
    ''' <param name="obj">The object whose property will be set.</param>
    ''' <param name="row">
    '''  The key-value pair containing the property name and value.
    ''' </param>
    ''' <param name="[property]">
    '''  The <see cref="PropertyInfo"/> of the property to set.
    ''' </param>
    Private Sub SetDateProperty(Of T As {Class, New})(
            obj As T,
            row As KeyValuePair(Of String, String),
            [property] As PropertyInfo)
        Try
            Dim propertyInfo As PropertyInfo = obj.GetType.GetProperty(name:=$"{[property].Name}AsString")
            If propertyInfo Is Nothing Then
                Stop
            End If
            propertyInfo.SetValue(obj, row.Value, index:=Nothing)
        Catch ex As Exception
            Stop
        End Try
    End Sub

    Private Sub SetupPumpTimeZoneInfo(mainForm As Form1, kvp As KeyValuePair(Of String, String))
        If s_useLocalTimeZone Then
            PumpTimeZoneInfo = TimeZoneInfo.Local
        Else
            PumpTimeZoneInfo = CalculateTimeZone(timeZoneName:=PatientData.ClientTimeZoneName)
            Dim messageButtons As MessageBoxButtons
            If PumpTimeZoneInfo Is Nothing Then
                Dim text As String
                If String.IsNullOrWhiteSpace(kvp.Value) Then
                    text = $"Your pump appears To be off-line, " &
                        "some values will be wrong do you want to continue? " &
                        $"If you select OK '{TimeZoneInfo.Local.Id}' will be " &
                        "used as you local time and you will not be prompted further. " &
                        "Cancel will Exit."
                    messageButtons = MessageBoxButtons.OKCancel
                Else
                    text = $"Your pump TimeZone '{kvp.Value}' is not recognized," &
                        " do you want to exit? " &
                        $"If you select No permanently use '{TimeZoneInfo.Local.Id}''? " &
                        $"If you select Yes '{TimeZoneInfo.Local.Id}' will be used " &
                        "and you will not be prompted further. " &
                        $"No will use '{TimeZoneInfo.Local.Id}' until you restart program. " &
                        "Cancel will exit program. Please open an issue and provide " &
                        $"the name '{kvp.Value}'. " &
                        "After selecting 'Yes' you can change the behavior " &
                        "under the Options Menu."
                    messageButtons = MessageBoxButtons.YesNoCancel
                End If
                Dim result As DialogResult =
                    MessageBox.Show(text,
                                    caption:="TimeZone Unknown",
                                    buttons:=messageButtons,
                                    icon:=MessageBoxIcon.Question)

                s_useLocalTimeZone = True
                PumpTimeZoneInfo = TimeZoneInfo.Local
                Select Case result
                    Case DialogResult.Yes
                        My.Settings.UseLocalTimeZone = True
                    Case DialogResult.Cancel
                        mainForm.Close()
                End Select
            End If
        End If
    End Sub

    Private Function ShowPumpBannerState() As Boolean
        Return s_pumpBannerStateValue.Count > 0 AndAlso
               s_pumpBannerStateValue(index:=0).Values(index:=0) <> "LOAD_RESERVOIR"
    End Function

    ''' <summary>
    '''  Converts a JSON string representing an array of objects to a
    '''  <see cref="List(Of SG)"/>.
    ''' </summary>
    ''' <param name="json">The JSON string to convert.</param>
    ''' <returns>A <see cref="List"/> of <see cref="SG"/> objects.</returns>
    Private Function ToListOfSgs(json As String) As List(Of SG)
        Dim jsonList As List(Of Dictionary(Of String, JsonElement))
        Try
            jsonList = json.FromJson(Of List(Of Dictionary(Of String, JsonElement)))()
        Catch ex As Exception
            Return New List(Of SG)()
        End Try
        Dim resultDictionaryArray As New List(Of Dictionary(Of String, String))
        For Each e As IndexClass(Of Dictionary(Of String, JsonElement)) In jsonList.WithIndex
            Dim resultDictionary As New Dictionary(Of String, String)(Comparer)
            For Each item As KeyValuePair(Of String, JsonElement) In e.Value
                If item.Key = "sg" Then
                    resultDictionary.Add(item.Key, value:=item.ScaleSg)
                Else
                    resultDictionary.Add(item.Key, value:=item.Value.ElementToString())
                End If
            Next
            resultDictionaryArray.Add(item:=resultDictionary)
        Next
        Return resultDictionaryArray.ToSgList()
    End Function

    ''' <summary>
    '''  Converts a list of dictionaries representing JSON objects
    '''  to a list of <see cref="SG"/> objects.
    ''' </summary>
    ''' <param name="json">The list of dictionaries to convert.</param>
    ''' <returns>A list of <see cref="SG"/> objects.</returns>
    <Extension>
    Private Function ToSgList(json As List(Of Dictionary(Of String, String))) As List(Of SG)
        Dim sGs As New List(Of SG)
        Dim yesterday As Date = PatientData.LastConduitUpdateServerDateTime.Epoch2PumpDateTime - Eleven55PmSpan

        ' Build list first
        Dim count As Integer = 0
        For index As Integer = 0 To json.Count - 1
            Dim item As New SG(json:=json(index), index:=count)
            If index > 0 OrElse item.IsSgRecordValid Then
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
    '''  Handles complex items in a key-value row, splitting and processing values
    '''  for summary records.
    ''' </summary>
    ''' <param name="kvp">The key-value pair row to process.</param>
    ''' <param name="recordNumber">The index of the row.</param>
    ''' <param name="key">The key for the summary record.</param>
    ''' <param name="listOfSummaryRecords">
    '''  The list to which summary records are added.
    ''' </param>
    ''' <param name="isTitle"></param>
    Friend Sub HandleComplexItems(kvp As KeyValuePair(Of String, String),
                                  ByRef recordNumber As Single,
                                  key As String,
                                  listOfSummaryRecords As List(Of SummaryRecord),
                                  isTitle As Boolean)

        ' First try to parse the value as JSON object and enumerate properties.
        If Not String.IsNullOrWhiteSpace(kvp.Value) Then
            Try
                Dim elem As JsonElement
                Dim idx As Integer = 0
                Try
                    Dim t As Type
                    Try
                        elem = kvp.Value.FromJson(Of JsonElement)()
                        t = elem.GetType
                    Catch ex As Exception
                        elem = Nothing
                        t = GetType(String)
                    End Try
                    Select Case t
                        Case GetType(JsonElement)
                            elem = kvp.Value.FromJson(Of JsonElement)()
                            If Not elem.IsEmpty Then
                                Select Case elem.ValueKind
                                    Case JsonValueKind.Object
                                        For Each prop As JsonProperty In elem.EnumerateObject()
                                            Dim childKey As String = prop.Name
                                            Dim childValue As String = prop.Value.ElementToString()
                                            Dim message As String = String.Empty
                                            If kvp.Key.EqualsNoCase("AdditionalInfo") Then
                                                If childKey.EqualsNoCase("sensorUpdateTime") Then
                                                    message = GetSensorUpdateTime(key:=childValue)
                                                End If
                                            End If
                                            If childKey = "time" Then
                                                Dim result As Date
                                                message =
                                                    If(childValue.TryParseDate(key:="", result),
                                                       result.ToShortDateTime(showSeconds:=False),
                                                       String.Empty)
                                            ElseIf childKey = "duration" Then
                                                message = (CLng(childValue) \ 60).ToHrMinText()
                                            ElseIf childKey = "sensorType" Then
                                                message = childValue.Trim.ToTitle
                                            Else
                                                message = If(isTitle,
                                                             childValue?.Trim.ToTitle,
                                                             childValue)
                                            End If

                                            Dim recordNumber1 As Single =
                                                CSng(recordNumber + ((idx + 1) / 10))
                                            Dim item As New SummaryRecord(recordNumber:=recordNumber1,
                                                                          key:=$"{key}:{childKey.Trim}",
                                                                          value:=childKey,
                                                                          message)
                                            listOfSummaryRecords.Add(item)
                                            idx += 1
                                        Next
                                        Return
                                    Case JsonValueKind.Undefined
                                        Stop
                                    Case JsonValueKind.Array
                                        Stop
                                    Case JsonValueKind.String
                                        Dim item As New SummaryRecord(recordNumber,
                                                                      kvp.Key,
                                                                      value:=kvp.Value.ToString(),
                                                                      message:="")

                                    Case JsonValueKind.Number,
                                         JsonValueKind.String,
                                         JsonValueKind.True,
                                         JsonValueKind.False
                                        Dim item As New SummaryRecord(recordNumber,
                                                                      kvp.Key,
                                                                      value:=kvp.Value.ToString(),
                                                                      message:="")
                                        listOfSummaryRecords.Add(item)
                                    Case JsonValueKind.Null
                                        Stop
                                End Select

                            End If
                        Case GetType(String)
                            ' Legacy fallback: defensive handling of "key = value" style entries.
                            Dim valueDictionary As Dictionary(Of String, String) =
                            kvp.Value.ToStringDictionary()
                            Dim separator As String() = New String() {" = "}
                            For Each e As IndexClass(Of String) In valueDictionary.Keys.WithIndex
                                Dim message As String = String.Empty
                                Dim strings As String() = e.Value.Split(separator, options:=StringSplitOptions.None)
                                If strings.Length < 2 Then
                                    ' Skip malformed entry
                                    Continue For
                                End If
                                If kvp.Key.EqualsNoCase("AdditionalInfo") AndAlso
                                    strings(0).EqualsNoCase("sensorUpdateTime") Then

                                    message = GetSensorUpdateTime(key:=strings(1))
                                End If
                                Dim recordNumber1 As Single =
                                    CSng(recordNumber + ((e.Index + 1) / 10))
                                Dim item As New SummaryRecord(recordNumber:=recordNumber1,
                                                              key:=$"{key}:{strings(0).Trim}",
                                                              value:=strings(1).Trim,
                                                              message)
                                listOfSummaryRecords.Add(item)
                            Next
                        Case Else
                            Stop
                    End Select
                Catch ex As Exception
                    elem = Nothing
                End Try
            Catch ex As JsonException
                ' Not JSON or malformed; fall through to legacy parsing.
                Stop
            End Try
        End If

        listOfSummaryRecords.Add(
            item:=New SummaryRecord(recordNumber,
                                    key,
                                    value:="",
                                    message:=""))
        Return
    End Sub

    ''' <summary>
    '''  Handles complex items in a key-value row, splitting and processing values
    '''  for summary records.
    ''' </summary>
    ''' <param name="kvp">The key-value pair row to process.</param>
    ''' <param name="recordNumber">The index of the row.</param>
    ''' <param name="key">The key for the summary record.</param>
    ''' <param name="listOfSummaryRecords">
    '''  The list to which summary records are added.
    ''' </param>
    ''' <param name="isTitle"></param>
    Friend Sub HandleComplexItemsString(kvp As KeyValuePair(Of String, String),
                                        ByRef recordNumber As Single,
                                        key As String,
                                        listOfSummaryRecords As List(Of SummaryRecord),
                                        isTitle As Boolean)

        ' First try to parse the value as JSON object and enumerate properties.
        If Not String.IsNullOrWhiteSpace(kvp.Value) Then
            Dim t As Type = kvp.Value.GetType
            Select Case t
                Case GetType(JsonElement)
                    Stop
                Case GetType(String)
                    If Not kvp.Value.IsValidJson() Then
                        Dim idx As Integer = 0
                        For Each r As SummaryRecord In listOfSummaryRecords
                            If r.Key.StartsWithNoCase(value:=key) Then
                                idx += 1
                            End If
                        Next
                        If idx > 0 Then
                            recordNumber -= 1
                        End If

                        Dim message As String =
                            If(isTitle AndAlso Not kvp.Key.Contains(value:="Time"),
                               kvp.Value.ToTitle,
                               kvp.Value)
                        Dim recordNumber1 As Single = CSng(recordNumber + ((idx + 1) / 10))
                        Dim item As New SummaryRecord(recordNumber:=recordNumber1,
                                                      kvp.Key,
                                                      kvp.Value,
                                                      message)
                        listOfSummaryRecords.Add(item)
                    Else
                        HandleComplexItems(kvp,
                                           recordNumber,
                                           key,
                                           listOfSummaryRecords,
                                           isTitle)
                    End If
                Case Else
                    Stop
            End Select
        End If
    End Sub

    ''' <summary>
    '''  Checks if the <see cref="PatientData"/> is empty or not.
    ''' </summary>
    ''' <returns>
    '''  <see langword="True"/> if <see cref="PatientData"/> is empty;
    '''  otherwise, <see langword="False"/>.
    ''' </returns>
    Friend Function IsPatientDataEmpty() As Boolean
        Return PatientData Is Nothing
    End Function

    ''' <summary>
    '''  Updates the data tables and summary records in the
    '''  <paramref name="mainForm"/> based on the most recent data.
    ''' </summary>
    ''' <param name="mainForm">The main form instance to update.</param>
    <Extension>
    Friend Sub UpdateDataTables(mainForm As Form1)
        If IsPatientDataEmpty() Then
            Exit Sub
        End If

        ListOfSummaryRecords.Clear()

        PumpTimeZoneInfo = CalculateTimeZone(timeZoneName:=PatientData.ClientTimeZoneName)
        NativeMmolL =
            MapUnitString(key:=PatientData.BgUnits).Equals(value:="mmol/L")

        If PatientData.TherapyAlgorithmState IsNot Nothing Then
            InAutoMode = PatientData.TherapyAlgorithmState.AutoModeReadinessState = "NO_ACTION_REQUIRED" AndAlso
                s_basalTypes.Contains(value:=PatientData.TherapyAlgorithmState.AutoModeShieldState)
        End If

        s_sgRecords = If(PatientData.Sgs Is Nothing,
                         New List(Of SG),
                         ToListOfSgs(json:=PatientData.Sgs.ToJson))

        mainForm.MaxBasalPerHourLabel.Text =
            If(PatientData.Markers.Count > 0,
               CollectMarkers(),
               String.Empty)

        s_systemStatusTimeRemaining = Nothing

        ' Get all public instance properties
        Const bindingAttr As BindingFlags = BindingFlags.Public Or BindingFlags.Instance
        Dim props As PropertyInfo() =
            PatientData.GetType().GetProperties(bindingAttr)

        Dim recentData As Dictionary(Of String, String) =
                PatientDataElement.ToStringDictionary()
        For Each c As IndexClass(Of PropertyInfo) In props.WithIndex
            Dim prop As PropertyInfo = c.Value
            Dim index As Integer = c.Index
            Dim key As ServerDataEnum = CType(c.Index, ServerDataEnum)
            Dim predicate As Func(Of KeyValuePair(Of String, String), Boolean) =
                Function(k As KeyValuePair(Of String, String)) As Boolean
                    Return k.Key = prop.Name
                End Function
            Dim kvp As KeyValuePair(Of String, String) =
                recentData.Where(predicate).SingleOrDefault()
            If kvp.Key = Nothing Then
                Continue For
            End If
            Dim recordNumber As Single = c.Index
            Dim message As String
            Dim item As SummaryRecord
            Select Case key
                Case ServerDataEnum.clientTimeZoneName
                    item = New SummaryRecord(recordNumber,
                                             key,
                                             kvp.Value)
                    ListOfSummaryRecords.Add(item)
                    SetupPumpTimeZoneInfo(mainForm, kvp)
                Case ServerDataEnum.lastName
                    ListOfSummaryRecords.Add(item:=New SummaryRecord(recordNumber, kvp))

                Case ServerDataEnum.firstName
                    item = New SummaryRecord(recordNumber,
                                             key,
                                             value:=PatientData.FirstName)
                    ListOfSummaryRecords.Add(item)

                Case ServerDataEnum.appModelType
                    ListOfSummaryRecords.Add(item:=New SummaryRecord(recordNumber, kvp))

                Case ServerDataEnum.appModelNumber
                    ListOfSummaryRecords.Add(item:=New SummaryRecord(recordNumber, kvp))

                Case ServerDataEnum.currentServerTime
                    message = kvp.Value.Epoch2DateTimeString()
                    item = New SummaryRecord(recordNumber, kvp, message)
                    ListOfSummaryRecords.Add(item)

                Case ServerDataEnum.conduitSerialNumber
                    ListOfSummaryRecords.Add(item:=New SummaryRecord(recordNumber, kvp))

                Case ServerDataEnum.conduitBatteryLevel
                    message = $"Phone battery is at {kvp.Value}%."
                    item = New SummaryRecord(recordNumber, kvp, message)
                    ListOfSummaryRecords.Add(item)

                Case ServerDataEnum.conduitBatteryStatus
                    message = $"Phone battery status is {kvp.Value.ToLower()}."
                    item = New SummaryRecord(recordNumber, kvp, message)
                    ListOfSummaryRecords.Add(item)

                Case ServerDataEnum.lastConduitDateTime
                    Dim provider As CultureInfo = CultureInfo.CurrentUICulture
                    kvp = New KeyValuePair(Of String, String)(
                        key:=NameOf(ServerDataEnum.lastConduitDateTime),
                        value:=kvp.Value.CDateOrDefault(kvp.Key, provider))
                    message = $"Phone time is {kvp.Value}"
                    item = New SummaryRecord(recordNumber, kvp, message)
                    ListOfSummaryRecords.Add(item)

                Case ServerDataEnum.lastConduitUpdateServerDateTime
                    message = kvp.Value.Epoch2DateTimeString
                    item = New SummaryRecord(recordNumber, kvp, message)
                    ListOfSummaryRecords.Add(item)

                Case ServerDataEnum.medicalDeviceFamily
                    item = New SummaryRecord(recordNumber, kvp)
                    ListOfSummaryRecords.Add(item)

                Case ServerDataEnum.medicalDeviceInformation
                    HandleComplexItems(kvp,
                                       recordNumber,
                                       key:="medicalDeviceInformation",
                                       ListOfSummaryRecords,
                                       isTitle:=False)
                    Dim deviceSerialNumber As String = PatientData.MedicalDeviceInformation.DeviceSerialNumber
                    mainForm.SerialNumberButton.Text = $"{deviceSerialNumber} Details..."

                Case ServerDataEnum.medicalDeviceTime
                    ' In Local Time
                    message = kvp.Value.Epoch2DateTimeString(isLocalTime:=True)
                    item = New SummaryRecord(recordNumber, kvp, message)
                    ListOfSummaryRecords.Add(item)

                Case ServerDataEnum.lastMedicalDeviceDataUpdateServerTime
                    message = kvp.Value.Epoch2DateTimeString
                    item = New SummaryRecord(recordNumber, kvp, message)
                    ListOfSummaryRecords.Add(item)

                Case ServerDataEnum.cgmInfo
                    HandleComplexItems(kvp,
                                       recordNumber,
                                       key:="cgmInfo",
                                       ListOfSummaryRecords,
                                       isTitle:=False)

                Case ServerDataEnum.calFreeSensor
                    ListOfSummaryRecords.Add(item:=New SummaryRecord(recordNumber, kvp))

                Case ServerDataEnum.calibStatus
                    Dim messageTableName As String = NameOf(s_calibrationMessages)
                    item = New SummaryRecord(recordNumber,
                                             kvp,
                                             messages:=s_calibrationMessages,
                                             messageTableName)
                    ListOfSummaryRecords.Add(item)

                Case ServerDataEnum.calibrationIconId
                    ListOfSummaryRecords.Add(item:=New SummaryRecord(recordNumber, kvp))

                Case ServerDataEnum.timeToNextEarlyCalibrationMinutes
                    If kvp.Value = "15555" Then
                        message = "Calibration Free Sensor"
                        item = New SummaryRecord(recordNumber, kvp, message)
                        ListOfSummaryRecords.Add(item)
                    Else
                        item = New SummaryRecord(recordNumber, kvp)
                        ListOfSummaryRecords.Add(item)
                    End If

                Case ServerDataEnum.timeToNextCalibrationMinutes,
                     ServerDataEnum.timeToNextCalibrationRecommendedMinutes
                    If kvp.Value = "-1" Then
                        message = "Calibration Free Sensor"
                        item = New SummaryRecord(recordNumber, kvp, message)
                        ListOfSummaryRecords.Add(item)
                    Else
                        item = New SummaryRecord(recordNumber, kvp)
                        ListOfSummaryRecords.Add(item)
                    End If

                Case ServerDataEnum.timeToNextCalibHours
                    Dim timeToNextCalibrationHours As Byte = Byte.Parse(kvp.Value)
                    If timeToNextCalibrationHours = Byte.MaxValue Then
                        message = "Calibration Free Sensor"
                        item = New SummaryRecord(recordNumber, kvp, message)
                        ListOfSummaryRecords.Add(item)
                    Else
                        message = $"{CInt(timeToNextCalibrationHours).ToHoursMinutes}"
                        item = New SummaryRecord(recordNumber, kvp, message)
                        ListOfSummaryRecords.Add(item)
                    End If

                Case ServerDataEnum.finalCalibration
                    If CBool(kvp.Value) Then
                        s_timeToNextCalibrationMinutes = -1
                    End If
                    ListOfSummaryRecords.Add(item:=New SummaryRecord(recordNumber, kvp))

                Case ServerDataEnum.sensorDurationMinutes
                    Dim sensorDurationMinutes As Integer = CInt(kvp.Value)
                    message = sensorDurationMinutes.MinutesToDaysHoursMinutes
                    item = New SummaryRecord(recordNumber, kvp, message)
                    ListOfSummaryRecords.Add(item)

                Case ServerDataEnum.sensorDurationHours
                    Dim sensorDurationHours As Integer = CInt(kvp.Value)
                    message = sensorDurationHours.HoursToDaysAndHours(shortHr:=False)
                    item = New SummaryRecord(recordNumber, kvp, message)
                    ListOfSummaryRecords.Add(item)

                Case ServerDataEnum.transmitterPairedTime
                    ListOfSummaryRecords.Add(item:=New SummaryRecord(recordNumber, kvp))

                Case ServerDataEnum.systemStatusTimeRemaining
                    s_systemStatusTimeRemaining =
                        New TimeSpan(hours:=0, minutes:=PatientData.SystemStatusTimeRemaining, seconds:=0)
                    ListOfSummaryRecords.Add(item:=New SummaryRecord(recordNumber, kvp))

                Case ServerDataEnum.gstBatteryLevel
                    message =
                        If(kvp.Value = "-1" OrElse kvp.Value = "255",
                           "Integrated Transmitter so N/A.",
                           $"Transmitter battery is at {kvp.Value}%.")
                    item = New SummaryRecord(recordNumber, kvp, message)
                    ListOfSummaryRecords.Add(item)

                Case ServerDataEnum.pumpBannerState
                    s_pumpBannerStateValue = JsonToListOfDictionary(json:=kvp.Value)
                    item = New SummaryRecord(recordNumber,
                                             key,
                                             value:=ClickToShowDetails)
                    ListOfSummaryRecords.Add(item)
                    mainForm.PumpBannerStateLabel.Visible = ShowPumpBannerState()

                Case ServerDataEnum.therapyAlgorithmState
                    item = New SummaryRecord(recordNumber,
                                             key,
                                             value:=ClickToShowDetails)
                    ListOfSummaryRecords.Add(item)

                Case ServerDataEnum.reservoirLevelPercent
                    message = $"Reservoir is {PatientData.ReservoirLevelPercent}% full."
                    item = New SummaryRecord(recordNumber, kvp, message)
                    ListOfSummaryRecords.Add(item)

                Case ServerDataEnum.reservoirAmount
                    message = $"Full reservoir holds {PatientData.ReservoirAmount}U."
                    item = New SummaryRecord(recordNumber, kvp, message)
                    ListOfSummaryRecords.Add(item)

                Case ServerDataEnum.pumpSuspended
                    item = New SummaryRecord(recordNumber, kvp)
                    ListOfSummaryRecords.Add(item)

                Case ServerDataEnum.pumpBatteryLevelPercent
                    message = $"Pump battery is at {kvp.Value}%."
                    item = New SummaryRecord(recordNumber, kvp, message)
                    ListOfSummaryRecords.Add(item)

                Case ServerDataEnum.isPumpCharging
                    Dim pumpCharging As String =
                        If(CBool(kvp.Value),
                           "is",
                           "is not")
                    message = $"Pump {pumpCharging} charging!"
                    item = New SummaryRecord(recordNumber, kvp, message)
                    ListOfSummaryRecords.Add(item)

                Case ServerDataEnum.reservoirRemainingUnits
                    message = $"Reservoir has {PatientData.ReservoirRemainingUnits}U remaining."
                    item = New SummaryRecord(recordNumber, kvp, message)
                    ListOfSummaryRecords.Add(item)

                Case ServerDataEnum.infusionStatus,
                     ServerDataEnum.reservoirStatus

                    message = $"{kvp.Key.ToTitleCase} is {kvp.Value.ToTitle}"
                    item = New SummaryRecord(recordNumber, kvp, message)
                    ListOfSummaryRecords.Add(item)

                Case ServerDataEnum.infusionRemainingDuration
                    message =
                        $"Infusion Set has {PatientData.InfusionRemainingDuration.MinutesToDaysHoursMinutes} left."
                    item = New SummaryRecord(recordNumber, kvp, message)
                    ListOfSummaryRecords.Add(item)

                Case ServerDataEnum.conduitInRange
                    Dim conduitInRange As String =
                        If(PatientData.ConduitInRange,
                           "is",
                           "is not")
                    message = $"Phone {conduitInRange} in range of pump."
                    item = New SummaryRecord(recordNumber, kvp, message)
                    ListOfSummaryRecords.Add(item)

                Case ServerDataEnum.conduitMedicalDeviceInRange
                    Dim pumpInRange As String =
                        If(CBool(kvp.Value),
                           "is",
                           "is not")
                    message = $"Pump {pumpInRange} in range of phone"
                    item = New SummaryRecord(recordNumber, kvp, message)
                    ListOfSummaryRecords.Add(item)

                Case ServerDataEnum.conduitSensorInRange
                    Dim transmitterInRange As String =
                        If(PatientData.ConduitSensorInRange,
                           "is",
                           "is not")
                    message = $"Transmitter {transmitterInRange} in range of pump."
                    item = New SummaryRecord(recordNumber, kvp, message)
                    ListOfSummaryRecords.Add(item)

                Case ServerDataEnum.systemStatusMessage
                    item = New SummaryRecord(recordNumber,
                                             kvp,
                                             messages:=s_sensorMessages,
                                             messageTableName:=NameOf(s_sensorMessages))
                    ListOfSummaryRecords.Add(item)
                    If kvp.Value <> "NO_ERROR_MESSAGE" Then
                        Dim startKey As String = "System Status Message: "
                        UpdateMessage(message:=$"{startKey}{kvp.Value}.", startKey)
                    End If

                Case ServerDataEnum.sensorState
                    item = New SummaryRecord(recordNumber,
                                             kvp,
                                             messages:=s_sensorMessages,
                                             messageTableName:=NameOf(s_sensorMessages))
                    ListOfSummaryRecords.Add(item)

                Case ServerDataEnum.gstCommunicationState
                    ListOfSummaryRecords.Add(item:=New SummaryRecord(recordNumber, kvp))

                Case ServerDataEnum.pumpCommunicationState
                    ListOfSummaryRecords.Add(item:=New SummaryRecord(recordNumber, kvp))

                Case ServerDataEnum.timeFormat
                    ListOfSummaryRecords.Add(item:=New SummaryRecord(recordNumber, kvp))

                Case ServerDataEnum.bgUnits
                    item = New SummaryRecord(recordNumber, kvp, message:=BgUnits)
                    ListOfSummaryRecords.Add(item)

                Case ServerDataEnum.maxAutoBasalRate
                    ListOfSummaryRecords.Add(item:=New SummaryRecord(recordNumber, kvp))

                Case ServerDataEnum.maxBolusAmount
                    ListOfSummaryRecords.Add(item:=New SummaryRecord(recordNumber, kvp))

                Case ServerDataEnum.sgBelowLimit
                    ListOfSummaryRecords.Add(item:=New SummaryRecord(recordNumber, kvp))

                Case ServerDataEnum.approvedForTreatment
                    ListOfSummaryRecords.Add(item:=New SummaryRecord(recordNumber, kvp))

                Case ServerDataEnum.lastAlarm
                    item = New SummaryRecord(recordNumber,
                                             key,
                                             value:=ClickToShowDetails)
                    ListOfSummaryRecords.Add(item)

                Case ServerDataEnum.activeInsulin
                    s_activeInsulin = PatientData.ActiveInsulin
                    If String.IsNullOrEmpty(value:=PatientData.ActiveInsulin.DateTimeAsString) Then
                        s_activeInsulin.DateTimeAsString =
                            PatientData.ActiveInsulin.DateTime.ToString()
                    End If

                    item = New SummaryRecord(recordNumber,
                                             key,
                                             value:=ClickToShowDetails)
                    ListOfSummaryRecords.Add(item)
                    If True Then

                    End If

                Case ServerDataEnum.basal
                    item = New SummaryRecord(recordNumber,
                                             key,
                                             value:=ClickToShowDetails)
                    ListOfSummaryRecords.Add(item)
                    BasalList(index:=0) =
                        If(String.IsNullOrWhiteSpace(kvp.Value),
                           New Basal,
                           PatientData.Basal)

                Case ServerDataEnum.lastSensorTime
                    ListOfSummaryRecords.Add(item:=New SummaryRecord(recordNumber, kvp))

                Case ServerDataEnum.lastSG
                    item = New SummaryRecord(recordNumber,
                                             key,
                                             value:=ClickToShowDetails)
                    ListOfSummaryRecords.Add(item)

                Case ServerDataEnum.lastSGTrend
                    ListOfSummaryRecords.Add(item:=New SummaryRecord(recordNumber, kvp))

                Case ServerDataEnum.limits
                    item = New SummaryRecord(recordNumber,
                                             key,
                                             value:=ClickToShowDetails)
                    ListOfSummaryRecords.Add(item)
                    LimitRecordsList.Clear()

                    If PatientData.Limits.Count > 0 Then
                        For Each limit As Limit In PatientData.Limits
                            If limit.Kind IsNot Nothing AndAlso (limit.HighLimit > 0 OrElse limit.LowLimit > 0) Then
                                LimitRecordsList.Add(item:=limit)
                            End If
                        Next
                    End If
                    LimitRecordsList = PatientData.Limits

                Case ServerDataEnum.belowHypoLimit
                    message =
                        $"Time below limit = {PercentOf24HoursToString(kvp.Value)}"
                    item = New SummaryRecord(recordNumber, kvp, message)
                    ListOfSummaryRecords.Add(item)

                Case ServerDataEnum.aboveHyperLimit
                    message = $"Time above limit = {PercentOf24HoursToString(kvp.Value)}"
                    item = New SummaryRecord(recordNumber, kvp, message)
                    ListOfSummaryRecords.Add(item)

                Case ServerDataEnum.timeInRange
                    message = $"Time in range = {PercentOf24HoursToString(kvp.Value)}"
                    item = New SummaryRecord(recordNumber, kvp, message)
                    ListOfSummaryRecords.Add(item)

                Case ServerDataEnum.averageSGFloat
                    ListOfSummaryRecords.Add(item:=New SummaryRecord(recordNumber, kvp))

                Case ServerDataEnum.averageSG
                    ListOfSummaryRecords.Add(item:=New SummaryRecord(recordNumber, kvp))

                Case ServerDataEnum.markers
                    item = New SummaryRecord(recordNumber,
                                             key,
                                             value:=ClickToShowDetails)
                    ListOfSummaryRecords.Add(item)

                Case ServerDataEnum.sgs
                    item = New SummaryRecord(recordNumber,
                                             key,
                                             value:=ClickToShowDetails)
                    ListOfSummaryRecords.Add(item)
                    s_lastSgValue = 0
                    If s_sgRecords.Count > 2 Then
                        s_lastSgValue = s_sgRecords.Item(index:=s_sgRecords.Count - 2).Sg
                    End If

                Case ServerDataEnum.notificationHistory
                    item = New SummaryRecord(recordNumber:=CSng(c.Index + 0.1),
                                             key:="activeNotification")
                    ListOfSummaryRecords.Add(item)
                    item = New SummaryRecord(recordNumber:=CSng(c.Index + 0.2),
                                             key:="clearedNotifications")
                    ListOfSummaryRecords.Add(item)
                    s_notificationHistoryValue = kvp.Value.JsonToDictionary()

                Case ServerDataEnum.reservoirIconSelection
                    ListOfSummaryRecords.Add(item:=New SummaryRecord(recordNumber, kvp))

                Case ServerDataEnum.infusionStatusIconSelection
                    ListOfSummaryRecords.Add(item:=New SummaryRecord(recordNumber, kvp))

                Case ServerDataEnum.pumpBatteryLevelTime
                    message = $"Pump Battery Level Time: {CInt(kvp.Value).MinutesToDaysHoursMinutes}."
                    ListOfSummaryRecords.Add(item:=New SummaryRecord(recordNumber, kvp, message))

                Case ServerDataEnum.pumpBatteryIconSelection
                    ListOfSummaryRecords.Add(item:=New SummaryRecord(recordNumber, kvp))

                Case ServerDataEnum.sensorLifeText
                    message = $"Sensor life: {kvp.Value}"
                    ListOfSummaryRecords.Add(item:=New SummaryRecord(recordNumber, kvp, message))

                Case ServerDataEnum.sensorLifeIcon
                    ListOfSummaryRecords.Add(item:=New SummaryRecord(recordNumber, kvp))

                Case Else
                    Stop
            End Select
        Next

    End Sub

    ''' <summary>
    '''  Updates the marker tabs in the <paramref name="mainForm"/>
    '''  with the latest marker data.
    ''' </summary>
    ''' <param name="mainForm">The main form instance to update.</param>
    <Extension>
    Friend Sub UpdateMarkerTabs(mainForm As Form1)
        With mainForm
            .TlpAutoBasalDelivery.DisplayDataTable(Of AutoBasalDelivery)(
                table:=AutoBasalDeliveryMarkers.ToDataTable(),
                className:=NameOf(AutoBasalDelivery),
                rowIndex:=ServerDataEnum.markers)

            .TlpAutoModeStatus.DisplayDataTable(Of AutoModeStatus)(
                table:=AutoModeStatusMarkers.ToDataTable(),
                className:=NameOf(AutoModeStatus),
                rowIndex:=ServerDataEnum.markers)

            .TlpBgReadings.DisplayDataTable(Of BgReading)(
                table:=BgReadingMarkers.ToDataTable(),
                className:=NameOf(BgReading),
                rowIndex:=ServerDataEnum.markers)

            .TlpInsulin.DisplayDataTable(Of Insulin)(
                table:=InsulinMarkers.ToDataTable(),
                className:=NameOf(Insulin),
                rowIndex:=ServerDataEnum.markers)

            .TlpMeal.DisplayDataTable(Of Meal)(
                table:=MealMarkers.ToDataTable(),
                className:=NameOf(Meal),
                rowIndex:=ServerDataEnum.markers)

            .TlpCalibration.DisplayDataTable(Of Calibration)(
                table:=CalibrationMarkers.ToDataTable(),
                className:=NameOf(Calibration),
                rowIndex:=ServerDataEnum.markers)

            .TlpLowGlucoseSuspended.DisplayDataTable(Of LowGlucoseSuspended)(
                table:=SuspendedMarkers.ToDataTable(),
                className:=NameOf(LowGlucoseSuspended),
                rowIndex:=ServerDataEnum.markers)

            .TlpTimeChange.DisplayDataTable(Of TimeChange)(
                table:=TimeChangeMarkers.ToDataTable(),
                className:=NameOf(TimeChange),
                rowIndex:=ServerDataEnum.markers)

            DisplayDataTable(Of BasalPerHour)(
                realPanel:=Nothing,
                table:=BasalPerHourList.ToDataTable(),
                dgv:=mainForm.DgvBasalPerHour,
                rowIndex:=0)
        End With

    End Sub

    ''' <summary>
    '''  Updates the pump banner state tab in the <paramref name="mainForm"/>
    '''  with the latest banner state data.
    ''' </summary>
    ''' <param name="mainForm">The main form instance to update.</param>
    <Extension>
    Friend Sub UpdatePumpBannerStateTab(mainForm As Form1)
        Dim listOfBannerState As New List(Of BannerState)
        For Each dic As Dictionary(Of String, String) In s_pumpBannerStateValue
            Dim typeValue As String = String.Empty
            If dic.TryGetValue(key:="type", value:=typeValue) Then
                Dim recordNumber As Integer = listOfBannerState.Count + 1
                Dim item As BannerState = dic.DictionaryToClass(Of BannerState)(recordNumber)
                listOfBannerState.Add(item)
                With mainForm
                    .PumpBannerStateLabel.Font =
                        New Font(FamilyName, emSize:=8.25F, style:=FontStyle.Bold)
                    Select Case typeValue
                        Case "BG_REQUIRED"
                            .PumpBannerStateLabel.BackColor = Color.CadetBlue
                            .PumpBannerStateLabel.ForeColor = .PumpBannerStateLabel.BackColor.ContrastingColor
                            .PumpBannerStateLabel.Text = "Enter BG Now"
                            .PumpBannerStateLabel.Visible = True
                            .PumpBannerStateLabel.Dock = DockStyle.Top

                        Case "DELIVERY_SUSPEND"
                            .PumpBannerStateLabel.BackColor = Color.Blue
                            .PumpBannerStateLabel.ForeColor = .PumpBannerStateLabel.BackColor.ContrastingColor
                            .PumpBannerStateLabel.Text = "Delivery Suspended"
                            .PumpBannerStateLabel.Visible = True
                            .PumpBannerStateLabel.Dock = DockStyle.Bottom

                        Case "LOAD_RESERVOIR"
                            .PumpBannerStateLabel.BackColor = Color.Yellow
                            .PumpBannerStateLabel.ForeColor = .PumpBannerStateLabel.BackColor.ContrastingColor
                            .PumpBannerStateLabel.Text = "Load Reservoir"
                            .PumpBannerStateLabel.Visible = ShowPumpBannerState()
                            .PumpBannerStateLabel.Dock = DockStyle.Bottom

                        Case "PROCESSING_BG"
                            Stop

                        Case "SG_BELOW_50_MGDL"
                            .PumpBannerStateLabel.BackColor = Color.IndianRed
                            .PumpBannerStateLabel.ForeColor = .PumpBannerStateLabel.BackColor.ContrastingColor
                            .PumpBannerStateLabel.Text = "SG Below 50 mg/dL"
                            .PumpBannerStateLabel.Visible = True
                            .PumpBannerStateLabel.Dock = DockStyle.Top

                        Case "SUSPENDED_BEFORE_LOW",
                             "SUSPENDED_ON_LOW"

                            .PumpBannerStateLabel.BackColor = Color.IndianRed
                            .PumpBannerStateLabel.ForeColor = .PumpBannerStateLabel.BackColor.ContrastingColor
                            .PumpBannerStateLabel.Text = typeValue.ToTitle()
                            .PumpBannerStateLabel.Visible = True
                            .PumpBannerStateLabel.Dock = DockStyle.Bottom
                            .PumpBannerStateLabel.Font = s_font_7Bold

                        Case "TEMP_BASAL"
                            .PumpBannerStateLabel.BackColor = Color.Blue
                            .PumpBannerStateLabel.ForeColor = Color.White
                            Dim bannerState As BannerState = PatientData.PumpBannerState(index:=0)
                            Dim hours As String = bannerState.TimeRemaining.ToHoursMinutes
                            .PumpBannerStateLabel.Text = $"Temp Basal {hours} hr"
                            .PumpBannerStateLabel.Visible = True
                            .PumpBannerStateLabel.Dock = DockStyle.Bottom
                            .PumpBannerStateLabel.Font = s_font_7Bold

                        Case "TEMP_TARGET"
                            Dim minutes As Integer = item.TimeRemaining
                            .PumpBannerStateLabel.BackColor = Color.Blue
                            .PumpBannerStateLabel.ForeColor = Color.Black
                            Dim target150 As Double = If(NativeMmolL,
                                                         8.3,
                                                         150)

                            Dim record As New OADateValueRecord(oaDate:=s_sgRecords.Last.GetOaDateTime,
                                                                sg:=CSng(target150))
                            s_circularOADateBuffer.Add(record)
                            .PumpBannerStateLabel.Text =
                                $"Temp Target {minutes.ToHoursMinutes} hr"
                            .PumpBannerStateLabel.Visible = True
                            .PumpBannerStateLabel.Dock = DockStyle.Bottom
                            .SmartGuardShieldPictureBox.Image =
                                GetBitmapFromCache(imageId:=ImageEnum.SmartGuardShieldExercise)

                        Case "WAIT_TO_CALIBRATE"
                            .PumpBannerStateLabel.BackColor = Color.IndianRed
                            .PumpBannerStateLabel.ForeColor = .PumpBannerStateLabel.BackColor.ContrastingColor
                            .PumpBannerStateLabel.Text = "Wait to Calibrate"
                            .PumpBannerStateLabel.Visible = True
                            .PumpBannerStateLabel.Dock = DockStyle.Top

                        Case "WAIT_TO_ENTER_BG"
                            .PumpBannerStateLabel.BackColor = Color.IndianRed
                            .PumpBannerStateLabel.ForeColor = .PumpBannerStateLabel.BackColor.ContrastingColor
                            .PumpBannerStateLabel.Text = "Wait to Enter BG"
                            .PumpBannerStateLabel.Visible = True
                            .PumpBannerStateLabel.Dock = DockStyle.Top

                        Case Else
                            Dim stackFrame As StackFrame
                            If s_showLogger Then
                                stackFrame = New StackFrame(skipFrames:=0, needFileInfo:=True)
                                MsgBox(
                                    heading:=$"{typeValue} Is unknown banner message!",
                                    prompt:=String.Empty,
                                    buttonStyle:=MsgBoxStyle.OkOnly Or MsgBoxStyle.Exclamation,
                                    title:=GetTitleFromStack(stackFrame))
                            End If
                    End Select
                    .PumpBannerStateLabel.ForeColor = ContrastingColor(baseColor:= .PumpBannerStateLabel.BackColor)
                End With
            Else
                Stop
            End If
        Next

        Dim safeBasalDuration As Integer =
            If(PatientData.TherapyAlgorithmState IsNot Nothing,
               PatientData.TherapyAlgorithmState.SafeBasalDuration,
               0)
        If safeBasalDuration > 0 Then
            mainForm.LastSgOrExitTimeLabel.Text =
                $"Exit In:{ TimeSpan.FromMinutes(safeBasalDuration).ToFormattedTimeSpan(unit:="hr")}"
            mainForm.LastSgOrExitTimeLabel.Visible = True
            mainForm.LastSgOrExitTimeLabel.CenterLabelOnParent()
        End If
        mainForm.TlpPumpBannerState.
            DisplayDataTable(Of BannerState)(
                table:=listOfBannerState.ToDataTable(),
                className:=NameOf(BannerState), rowIndex:=ServerDataEnum.pumpBannerState)
    End Sub

    ''' <summary>
    '''  Displays the compliance category for the available readings on one side of the range.
    ''' </summary>
    ''' <param name="label">The label to update.</param>
    ''' <param name="direction">The range direction displayed on the label.</param>
    ''' <param name="deviations">The sum of squared deviations.</param>
    ''' <param name="count">The number of readings used in the calculation.</param>
    Friend Sub UpdateTirComplianceLabel(label As Label, direction As String, deviations As Double, count As Integer)
        If count = 0 Then
            label.Text = $"{direction}{vbCrLf}N/A{Superscript2}"
            label.ForeColor = SystemColors.ControlText
            Return
        End If

        Dim deviation As Single = CSng(Math.Sqrt(d:=deviations / count)).RoundSg()
        Select Case True
            Case deviation <= 2
                label.Text = $"{direction}{vbCrLf}Excellent{Superscript2}"
                label.ForeColor = Color.LimeGreen
            Case deviation <= 4
                label.Text = $"{direction}{vbCrLf}({deviation}) OK{Superscript2}"
                label.ForeColor = Color.Yellow
            Case Else
                label.Text = $"{direction}{vbCrLf}({deviation}) Needs{vbCrLf}Improvement{Superscript2}"
                label.ForeColor = Color.Red
        End Select
    End Sub

    ''' <summary>
    '''  Creates a infusion set composite image by filling the transparent area of the base image
    '''  with a vertical fill representing the infusion set life, scaling the
    '''  transparent paint rectangle from the base image to the target size.
    ''' </summary>
    ''' <param name="imageId">The image ID.</param>
    ''' <param name="emptyImageId">
    '''  The image ID to use when the infusion set is empty.
    ''' </param>
    ''' <param name="canvasSize">The target size.</param>
    ''' <param name="infusionRemainingDuration">
    '''  The infusion remaining duration in minutes.
    ''' </param>
    ''' <returns>The composite bitmap.</returns>
    Public Function GetOrCreateInfusionComposite(imageId As ImageEnum,
                                                 emptyImageId As ImageEnum,
                                                 canvasSize As Size,
                                                 infusionRemainingDuration As Integer) As Bitmap
        Dim hours As Integer = infusionRemainingDuration \ 60
        Dim remainingMinutes As Integer = infusionRemainingDuration Mod 60

        Dim currentPercent As Single
        Dim fillColor As Color

        Const mode As MidpointRounding = MidpointRounding.AwayFromZero
        If hours > 24 Then
            currentPercent = 100.0F
            fillColor = Color.Lime
        ElseIf hours > 12 Then
            ' Map hours in range 13..24 to percentage 0..100 over a 12-hour window
            currentPercent = CSng(Math.Round(value:=(hours - 12) / 12.0F * 100.0F,
                                             digits:=0,
                                             mode))
            fillColor = Color.Goldenrod
        ElseIf hours > 0 Then
            ' Map hours in range 1..12 to percentage 0..100 over a 12-hour window
            currentPercent = CSng(Math.Round(value:=hours / 12.0F * 100.0F,
                                             digits:=0,
                                             mode))
            fillColor = Color.Red
        ElseIf remainingMinutes > 0 Then
            ' Map remainingMinutes in the range 1..59 to currentPercent 0..100 (linear)
            ' remainingMinutes = 59 -> currentPercent = 100
            ' remainingMinutes = 1  -> currentPercent = 0
            Dim clampedMinutes As Integer = Math.Max(1, Math.Min(59, remainingMinutes))
            currentPercent = CSng(Math.Round(value:=(clampedMinutes - 1) * (100.0F / 58.0F),
                                             digits:=0,
                                             mode))
            fillColor = Color.IndianRed
        Else
            Return GetBitmapFromCache(imageId:=emptyImageId,
                                      canvasSize)
        End If

        Return GetOrCreateComposite(imageId,
                                    canvasSize,
                                    currentPercent,
                                    fillColor)
    End Function

    ''' <summary>
    '''  Creates a pump battery composite image by filling the transparent area of the base image
    '''  with a vertical fill representing the battery level in minutes, scaling the
    '''  transparent paint rectangle from the base image to the target size.
    ''' </summary>
    ''' <param name="imageId">The image ID.</param>
    ''' <param name="canvasSize">The canvas size.</param>
    ''' <param name="pumpBatteryLevelMinutes">
    '''  The pump battery level in minutes.
    ''' </param>
    ''' <returns>The composite bitmap.</returns>
    Public Function GetOrCreatePumpBatteryComposite(imageId As ImageEnum,
                                                    canvasSize As Size,
                                                    pumpBatteryLevelMinutes As Integer) As Bitmap
        Dim hours As Integer = pumpBatteryLevelMinutes \ 60
        Dim remainingMinutes As Integer = pumpBatteryLevelMinutes Mod 60

        Dim currentPercent As Single
        Dim fillColor As Color

        ' Linear mapping of pumpBatteryLevelMinutes (0 .. maxMinutes) to 0..100 percentage
        Const maxHours As Integer = 11 ' cap at 11 hours -> treat >=11h as full
        Const mode As MidpointRounding = MidpointRounding.AwayFromZero
        Dim maxMinutes As Integer = maxHours * 60
        Dim clampedMinutes As Integer = Math.Max(0, Math.Min(maxMinutes, pumpBatteryLevelMinutes))
        currentPercent = CSng(Math.Round(value:=clampedMinutes / CSng(maxMinutes) * 100.0F,
                                         digits:=0,
                                         mode))

        ' Color only changes by ranges (green/yellow/red)
        If currentPercent >= 66.0F Then
            fillColor = Color.Lime
        ElseIf currentPercent >= 33.0F Then
            fillColor = Color.Yellow
        Else
            fillColor = Color.Red
        End If

        Return GetOrCreateComposite(imageId,
                                    canvasSize,
                                    currentPercent,
                                    fillColor)
    End Function

End Module
