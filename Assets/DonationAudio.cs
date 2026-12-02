using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using Debug = UnityEngine.Debug;
#endif

public sealed class DonationAudio : MonoBehaviour
{
    [SerializeField] private AudioSource source;
    [SerializeField] private AudioClip chime;
    [SerializeField] private bool readDonation = true;

#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
    private const string SpeechScript = @"
$ErrorActionPreference = 'Stop'
$text = [Text.Encoding]::UTF8.GetString([Convert]::FromBase64String([Console]::ReadLine()))
$path = [Text.Encoding]::UTF8.GetString([Convert]::FromBase64String([Console]::ReadLine()))
Add-Type -AssemblyName System.Runtime.WindowsRuntime
$type = [Windows.Media.SpeechSynthesis.SpeechSynthesizer, Windows.Media.SpeechSynthesis, ContentType=WindowsRuntime]
$resultType = [Windows.Media.SpeechSynthesis.SpeechSynthesisStream, Windows.Media.SpeechSynthesis, ContentType=WindowsRuntime]
$voice = $type::AllVoices | Where-Object { $_.Language -eq 'ko-KR' } | Select-Object -First 1
if (-not $voice) { exit 2 }
$speaker = [Activator]::CreateInstance($type)
try {
    $speaker.Voice = $voice
    $asTask = [System.WindowsRuntimeSystemExtensions].GetMethods() |
        Where-Object { $_.Name -eq 'AsTask' -and $_.IsGenericMethod -and
            $_.GetParameters().Count -eq 1 -and $_.GetParameters()[0].ParameterType.Name -eq 'IAsyncOperation`1' } |
        Select-Object -First 1
    $operation = $speaker.SynthesizeTextToStreamAsync($text)
    $task = $asTask.MakeGenericMethod($resultType).Invoke($null, @($operation))
    $speechStream = $task.GetAwaiter().GetResult()
    $inputStream = [System.IO.WindowsRuntimeStreamExtensions]::AsStreamForRead($speechStream)
    try {
        $outputStream = [IO.File]::Create($path)
        try { $inputStream.CopyTo($outputStream) } finally { $outputStream.Dispose() }
    } finally { $inputStream.Dispose() }
} finally { $speaker.Dispose() }";
    private static readonly string EncodedScript =
        Convert.ToBase64String(Encoding.Unicode.GetBytes(SpeechScript));

    private Process speechProcess;
    private Coroutine speechRoutine;
    private string wavePath;
    private AudioClip speechClip;
    private bool speechUnavailable;
#endif

    public bool IsPlaying
    {
        get
        {
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
            if (speechRoutine != null)
                return true;
#endif
            return source != null && source.isPlaying;
        }
    }

    public void Play(string speech)
    {
        if (source == null)
            return;

        StopPlayback();
        source.clip = chime;
        if (chime != null)
            source.Play();

#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
        if (readDonation && !speechUnavailable && TryStartSynthesis(speech))
            speechRoutine = StartCoroutine(PlaySpeech());
#endif
    }

    private void OnDisable()
    {
        StopPlayback();
    }

    private void StopPlayback()
    {
        if (source != null)
        {
            source.Stop();
            source.clip = null;
        }

#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
        if (speechRoutine != null)
        {
            StopCoroutine(speechRoutine);
            speechRoutine = null;
        }

        ReleaseSynthesis();
        if (speechClip != null)
        {
            Destroy(speechClip);
            speechClip = null;
        }
#endif
    }

#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
    private bool TryStartSynthesis(string speech)
    {
        wavePath = Path.Combine(Application.temporaryCachePath, $"donation-{Guid.NewGuid():N}.wav");
        var startInfo = new ProcessStartInfo
        {
            FileName = Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe"),
            Arguments = "-NoLogo -NoProfile -NonInteractive -EncodedCommand " + EncodedScript,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true
        };

        try
        {
            speechProcess = Process.Start(startInfo)
                ?? throw new InvalidOperationException("Windows 음성 프로세스가 생성되지 않았습니다.");
            speechProcess.StandardInput.WriteLine(Convert.ToBase64String(Encoding.UTF8.GetBytes(speech)));
            speechProcess.StandardInput.WriteLine(Convert.ToBase64String(Encoding.UTF8.GetBytes(wavePath)));
            speechProcess.StandardInput.Close();
            return true;
        }
        catch (Exception exception) when (exception is Win32Exception || exception is IOException
            || exception is InvalidOperationException)
        {
            Debug.LogWarning($"후원 TTS를 시작할 수 없습니다. {exception.Message}", this);
            ReleaseSynthesis();
            return false;
        }
    }

    private IEnumerator PlaySpeech()
    {
        // Give the coroutine caller its handle before any early exit.
        yield return null;
        double deadline = Time.realtimeSinceStartupAsDouble + 10;
        while (!speechProcess.HasExited && Time.realtimeSinceStartupAsDouble < deadline)
            yield return null;

        if (!speechProcess.HasExited || speechProcess.ExitCode != 0)
        {
            speechUnavailable = speechProcess.HasExited && speechProcess.ExitCode == 2;
            Debug.LogWarning(speechUnavailable
                ? "Windows 한국어 음성이 설치되어 있지 않아 후원 효과음만 재생합니다."
                : "후원 TTS 음성을 생성하지 못했습니다.", this);
            ReleaseSynthesis();
            speechRoutine = null;
            yield break;
        }

        using (var request = UnityWebRequestMultimedia.GetAudioClip(new Uri(wavePath).AbsoluteUri, AudioType.WAV))
        {
            request.timeout = 5;
            yield return request.SendWebRequest();
            if (request.result == UnityWebRequest.Result.Success)
                speechClip = DownloadHandlerAudioClip.GetContent(request);
            else
                Debug.LogWarning($"후원 TTS 오디오를 불러올 수 없습니다. {request.error}", this);
        }

        ReleaseSynthesis();
        while (source.isPlaying)
            yield return null;

        if (speechClip != null)
        {
            source.clip = speechClip;
            source.Play();
        }
        speechRoutine = null;
    }

    private void ReleaseSynthesis()
    {
        if (speechProcess != null)
        {
            try
            {
                if (!speechProcess.HasExited)
                {
                    speechProcess.Kill();
                    speechProcess.WaitForExit(100);
                }
            }
            catch (Exception exception) when (exception is Win32Exception || exception is InvalidOperationException)
            {
                Debug.LogWarning(exception.Message, this);
            }
            speechProcess.Dispose();
            speechProcess = null;
        }

        if (wavePath == null)
            return;

        try
        {
            File.Delete(wavePath);
        }
        catch (IOException exception)
        {
            Debug.LogWarning(exception.Message, this);
        }
        catch (UnauthorizedAccessException exception)
        {
            Debug.LogWarning(exception.Message, this);
        }
        wavePath = null;
    }
#endif
}
