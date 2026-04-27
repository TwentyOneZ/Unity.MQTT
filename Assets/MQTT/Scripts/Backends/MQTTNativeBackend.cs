using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Security;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using UnityEngine;

namespace MQTT
{
    /// <summary>
    /// Backend MQTT 3.1.1 nativo em C# para Editor, Windows, Linux e Android.
    /// WebGL continua usando o backend JavaScript devido a restricoes de socket.
    /// </summary>
    public class MQTTNativeBackend : IMQTTBackend
    {
        private const int ConnectTimeoutMilliseconds = 10000;
        private const int ReadTimeoutMilliseconds = 1000;
        private const int WriteTimeoutMilliseconds = 10000;
        private const int ReconnectDelayMilliseconds = 2000;
        private const ushort KeepAliveSeconds = 30;
        private const int MaxPacketSizeBytes = 1024 * 1024;

        private readonly MQTTManager manager;
        private readonly object stateLock = new object();
        private readonly object sendLock = new object();
        private readonly Dictionary<ushort, PendingIncomingPublish> pendingIncomingQos2 =
            new Dictionary<ushort, PendingIncomingPublish>();

        private MQTTConnectionSettings currentSettings;
        private TcpClient tcpClient;
        private Stream transportStream;
        private Thread workerThread;
        private bool initialized;
        private bool disposed;
        private bool stopRequested;
        private bool disconnectRequested;
        private bool connectionNotified;
        private bool awaitingPingResponse;
        private DateTime lastSendUtc;
        private DateTime pingSentUtc;
        private int nextPacketIdentifier = 1;

        private sealed class PendingIncomingPublish
        {
            public string Topic;
            public string Payload;
        }

        public MQTTNativeBackend(MQTTManager manager)
        {
            this.manager = manager;
        }

        public void Initialize()
        {
            initialized = true;
        }

        public void Tick()
        {
        }

        public void Connect(MQTTConnectionSettings settings)
        {
            if (!initialized)
            {
                Initialize();
            }

            lock (stateLock)
            {
                if (disposed)
                {
                    manager.NotifyError("O backend MQTT nativo ja foi descartado.");
                    return;
                }

                currentSettings = settings;
                disconnectRequested = false;
                stopRequested = false;

                if (workerThread != null && workerThread.IsAlive)
                {
                    return;
                }

                workerThread = new Thread(WorkerLoop)
                {
                    IsBackground = true,
                    Name = "MQTTNativeBackend"
                };
                workerThread.Start();
            }
        }

        public void Disconnect()
        {
            RequestStop(markAsDisposed: false);
            CloseTransport();
            JoinWorkerThread();
        }

        public void Subscribe(string topic, int qos)
        {
            if (string.IsNullOrWhiteSpace(topic))
            {
                return;
            }

            try
            {
                using (MemoryStream body = new MemoryStream())
                {
                    WriteUInt16(body, GetNextPacketIdentifier());
                    WriteString(body, topic);
                    body.WriteByte((byte)Mathf.Clamp(qos, 0, 2));
                    WritePacket(0x82, body.ToArray());
                }
            }
            catch (Exception ex)
            {
                if (!ShouldSuppressErrors())
                {
                    manager.NotifyError($"Falha ao assinar {topic} via backend MQTT nativo: {ex.Message}");
                }
            }
        }

        public void Unsubscribe(string topic)
        {
            if (string.IsNullOrWhiteSpace(topic))
            {
                return;
            }

            try
            {
                using (MemoryStream body = new MemoryStream())
                {
                    WriteUInt16(body, GetNextPacketIdentifier());
                    WriteString(body, topic);
                    WritePacket(0xA2, body.ToArray());
                }
            }
            catch (Exception ex)
            {
                if (!ShouldSuppressErrors())
                {
                    manager.NotifyError($"Falha ao remover assinatura de {topic} via backend MQTT nativo: {ex.Message}");
                }
            }
        }

        public void Publish(string topic, string payload, int qos, bool retained)
        {
            if (string.IsNullOrWhiteSpace(topic))
            {
                return;
            }

            try
            {
                int safeQos = Mathf.Clamp(qos, 0, 2);
                if (safeQos > 1)
                {
                    safeQos = 1;
                    Debug.LogWarning(
                        "MQTTNativeBackend: QoS 2 para publicacao nao esta implementado no backend nativo; usando QoS 1.");
                }

                byte header = (byte)(0x30 | (safeQos << 1) | (retained ? 0x01 : 0x00));
                using (MemoryStream body = new MemoryStream())
                {
                    WriteString(body, topic);
                    if (safeQos > 0)
                    {
                        WriteUInt16(body, GetNextPacketIdentifier());
                    }

                    byte[] payloadBytes = Encoding.UTF8.GetBytes(payload ?? string.Empty);
                    body.Write(payloadBytes, 0, payloadBytes.Length);
                    WritePacket(header, body.ToArray());
                }
            }
            catch (Exception ex)
            {
                if (!ShouldSuppressErrors())
                {
                    manager.NotifyError($"Falha ao publicar em {topic} via backend MQTT nativo: {ex.Message}");
                }
            }
        }

        public void Dispose()
        {
            RequestStop(markAsDisposed: true);
            CloseTransport();
            JoinWorkerThread();
            ClearPendingIncomingQos2();
        }

        private void WorkerLoop()
        {
            try
            {
                while (true)
                {
                    MQTTConnectionSettings settings = GetCurrentSettings();

                    try
                    {
                        OpenTransport(settings);
                        SendConnectPacket(settings);
                        WaitForConnAck();

                        connectionNotified = true;
                        manager.NotifyConnected();
                        ReceivePacketsLoop();
                    }
                    catch (Exception ex)
                    {
                        if (!ShouldSuppressErrors())
                        {
                            manager.NotifyError($"Falha no backend MQTT nativo: {ex.Message}");
                        }
                    }
                    finally
                    {
                        bool wasConnected = connectionNotified;
                        connectionNotified = false;
                        awaitingPingResponse = false;
                        ClearPendingIncomingQos2();
                        CloseTransport();

                        if (wasConnected)
                        {
                            manager.NotifyDisconnected();
                        }
                    }

                    if (!ShouldReconnect())
                    {
                        return;
                    }

                    WaitForReconnectDelay();
                    if (!ShouldReconnect())
                    {
                        return;
                    }
                }
            }
            finally
            {
                lock (stateLock)
                {
                    if (ReferenceEquals(workerThread, Thread.CurrentThread))
                    {
                        workerThread = null;
                    }
                }
            }
        }

        private void OpenTransport(MQTTConnectionSettings settings)
        {
            if (!settings.TryGetNativeEndpoint(out string host, out int port, out bool useSsl, out string errorMessage))
            {
                throw new InvalidOperationException(errorMessage);
            }

            TcpClient client = null;
            Stream openedStream = null;
            try
            {
                client = new TcpClient
                {
                    NoDelay = true,
                    ReceiveTimeout = ReadTimeoutMilliseconds,
                    SendTimeout = WriteTimeoutMilliseconds
                };

                IAsyncResult connectResult = client.BeginConnect(host, port, null, null);
                try
                {
                    if (!connectResult.AsyncWaitHandle.WaitOne(ConnectTimeoutMilliseconds))
                    {
                        client.Close();
                        throw new TimeoutException(
                            $"Tempo limite ao conectar no broker MQTT {host}:{port}.");
                    }

                    client.EndConnect(connectResult);
                }
                finally
                {
                    connectResult.AsyncWaitHandle.Close();
                }

                openedStream = client.GetStream();
                openedStream.ReadTimeout = ReadTimeoutMilliseconds;
                openedStream.WriteTimeout = WriteTimeoutMilliseconds;

                if (useSsl)
                {
                    SslStream sslStream = new SslStream(openedStream, false);
                    sslStream.ReadTimeout = ReadTimeoutMilliseconds;
                    sslStream.WriteTimeout = WriteTimeoutMilliseconds;
                    sslStream.AuthenticateAsClient(host);
                    openedStream = sslStream;
                }

                lock (sendLock)
                {
                    tcpClient = client;
                    transportStream = openedStream;
                    lastSendUtc = DateTime.UtcNow;
                    pingSentUtc = DateTime.MinValue;
                }
            }
            catch
            {
                try
                {
                    openedStream?.Dispose();
                }
                catch
                {
                }

                try
                {
                    client?.Close();
                }
                catch
                {
                }

                throw;
            }
        }

        private void SendConnectPacket(MQTTConnectionSettings settings)
        {
            using (MemoryStream body = new MemoryStream())
            {
                WriteString(body, "MQTT");
                body.WriteByte(0x04);

                byte connectFlags = 0;
                if (!string.IsNullOrEmpty(settings.Username))
                {
                    connectFlags |= 0x80;
                }

                if (!string.IsNullOrEmpty(settings.Password))
                {
                    connectFlags |= 0x40;
                }

                if (settings.CleanSession)
                {
                    connectFlags |= 0x02;
                }

                body.WriteByte(connectFlags);
                WriteUInt16(body, KeepAliveSeconds);
                WriteString(body, settings.ClientId);

                if (!string.IsNullOrEmpty(settings.Username))
                {
                    WriteString(body, settings.Username);
                }

                if (!string.IsNullOrEmpty(settings.Password))
                {
                    WriteString(body, settings.Password);
                }

                WritePacket(0x10, body.ToArray());
            }
        }

        private void WaitForConnAck()
        {
            DateTime deadline = DateTime.UtcNow.AddMilliseconds(ConnectTimeoutMilliseconds);

            while (DateTime.UtcNow < deadline)
            {
                if (IsStopRequested())
                {
                    throw new OperationCanceledException("Conexao MQTT cancelada.");
                }

                if (!TryReadPacket(out byte header, out byte[] body))
                {
                    continue;
                }

                int packetType = header >> 4;
                if (packetType != 2)
                {
                    HandlePacket(header, body);
                    continue;
                }

                if (body.Length < 2)
                {
                    throw new InvalidOperationException("Resposta CONNACK MQTT invalida.");
                }

                byte returnCode = body[1];
                if (returnCode != 0)
                {
                    throw new InvalidOperationException(GetConnAckErrorMessage(returnCode));
                }

                return;
            }

            throw new TimeoutException("Tempo limite aguardando CONNACK do broker MQTT.");
        }

        private void ReceivePacketsLoop()
        {
            while (!IsStopRequested())
            {
                SendPingIfNeeded();

                if (!TryReadPacket(out byte header, out byte[] body))
                {
                    continue;
                }

                HandlePacket(header, body);
            }
        }

        private void HandlePacket(byte fixedHeader, byte[] body)
        {
            int packetType = fixedHeader >> 4;
            switch (packetType)
            {
                case 3:
                    HandlePublishPacket(fixedHeader, body);
                    break;
                case 6:
                    HandlePubRel(body);
                    break;
                case 13:
                    break;
            }
        }

        private void HandlePublishPacket(byte fixedHeader, byte[] body)
        {
            int offset = 0;
            string topic = ReadString(body, ref offset);
            int qos = (fixedHeader >> 1) & 0x03;

            ushort packetIdentifier = 0;
            if (qos > 0)
            {
                packetIdentifier = ReadUInt16(body, ref offset);
            }

            int payloadLength = body.Length - offset;
            if (payloadLength < 0)
            {
                throw new InvalidOperationException("Pacote PUBLISH MQTT invalido.");
            }

            string payload = Encoding.UTF8.GetString(body, offset, payloadLength);

            if (qos == 0)
            {
                manager.NotifyMessageReceived(topic, payload);
                return;
            }

            if (qos == 1)
            {
                WritePacket(0x40, BuildPacketIdentifierBody(packetIdentifier));
                manager.NotifyMessageReceived(topic, payload);
                return;
            }

            lock (pendingIncomingQos2)
            {
                pendingIncomingQos2[packetIdentifier] = new PendingIncomingPublish
                {
                    Topic = topic,
                    Payload = payload
                };
            }

            WritePacket(0x50, BuildPacketIdentifierBody(packetIdentifier));
        }

        private void HandlePubRel(byte[] body)
        {
            if (body.Length < 2)
            {
                throw new InvalidOperationException("Pacote PUBREL MQTT invalido.");
            }

            int offset = 0;
            ushort packetIdentifier = ReadUInt16(body, ref offset);
            PendingIncomingPublish pendingPublish = null;

            lock (pendingIncomingQos2)
            {
                if (pendingIncomingQos2.TryGetValue(packetIdentifier, out pendingPublish))
                {
                    pendingIncomingQos2.Remove(packetIdentifier);
                }
            }

            WritePacket(0x70, BuildPacketIdentifierBody(packetIdentifier));

            if (pendingPublish != null)
            {
                manager.NotifyMessageReceived(pendingPublish.Topic, pendingPublish.Payload);
            }
        }

        private void SendPingIfNeeded()
        {
            lock (sendLock)
            {
                if (transportStream == null)
                {
                    return;
                }

                DateTime now = DateTime.UtcNow;
                if (awaitingPingResponse)
                {
                    if ((now - pingSentUtc).TotalSeconds >= KeepAliveSeconds)
                    {
                        throw new IOException("O broker MQTT nao respondeu ao PINGREQ dentro do prazo.");
                    }

                    return;
                }

                if ((now - lastSendUtc).TotalSeconds < KeepAliveSeconds)
                {
                    return;
                }
            }

            WritePacket(0xC0, Array.Empty<byte>());

            lock (sendLock)
            {
                awaitingPingResponse = true;
                pingSentUtc = DateTime.UtcNow;
            }
        }

        private bool TryReadPacket(out byte fixedHeader, out byte[] body)
        {
            fixedHeader = 0;
            body = Array.Empty<byte>();

            try
            {
                Stream openStream = GetOpenStream();
                int firstByte = openStream.ReadByte();
                if (firstByte < 0)
                {
                    throw new EndOfStreamException("A conexao MQTT foi encerrada pelo broker.");
                }

                fixedHeader = (byte)firstByte;
                int remainingLength = ReadRemainingLength(openStream);
                if (remainingLength < 0 || remainingLength > MaxPacketSizeBytes)
                {
                    throw new InvalidOperationException("Tamanho de pacote MQTT invalido.");
                }

                body = remainingLength == 0
                    ? Array.Empty<byte>()
                    : ReadExactly(openStream, remainingLength);

                lock (sendLock)
                {
                    awaitingPingResponse = false;
                }

                return true;
            }
            catch (Exception ex) when (IsReadTimeout(ex))
            {
                return false;
            }
            catch (InvalidOperationException) when (IsStopRequested())
            {
                return false;
            }
            catch (ObjectDisposedException) when (IsStopRequested())
            {
                return false;
            }
        }

        private void WritePacket(byte fixedHeader, byte[] body)
        {
            byte[] packetHeader = BuildFixedHeader(fixedHeader, body.Length);

            lock (sendLock)
            {
                if (transportStream == null)
                {
                    throw new InvalidOperationException("Nao ha conexao MQTT ativa.");
                }

                transportStream.Write(packetHeader, 0, packetHeader.Length);
                if (body.Length > 0)
                {
                    transportStream.Write(body, 0, body.Length);
                }

                transportStream.Flush();
                lastSendUtc = DateTime.UtcNow;
            }
        }

        private Stream GetOpenStream()
        {
            lock (sendLock)
            {
                if (transportStream == null)
                {
                    throw new InvalidOperationException("Nao ha conexao MQTT ativa.");
                }

                return transportStream;
            }
        }

        private void CloseTransport()
        {
            Stream streamToClose = null;
            TcpClient clientToClose = null;

            lock (sendLock)
            {
                streamToClose = transportStream;
                clientToClose = tcpClient;
                transportStream = null;
                tcpClient = null;
            }

            try
            {
                streamToClose?.Dispose();
            }
            catch
            {
            }

            try
            {
                clientToClose?.Close();
            }
            catch
            {
            }
        }

        private void RequestStop(bool markAsDisposed)
        {
            lock (stateLock)
            {
                stopRequested = true;
                disconnectRequested = true;
                if (markAsDisposed)
                {
                    disposed = true;
                }
            }
        }

        private bool ShouldReconnect()
        {
            lock (stateLock)
            {
                return !disposed && !stopRequested && !disconnectRequested && currentSettings.AutomaticReconnect;
            }
        }

        private bool ShouldSuppressErrors()
        {
            lock (stateLock)
            {
                return disposed || stopRequested || disconnectRequested;
            }
        }

        private bool IsStopRequested()
        {
            lock (stateLock)
            {
                return stopRequested || disposed;
            }
        }

        private MQTTConnectionSettings GetCurrentSettings()
        {
            lock (stateLock)
            {
                return currentSettings;
            }
        }

        private void JoinWorkerThread()
        {
            Thread threadToJoin;

            lock (stateLock)
            {
                threadToJoin = workerThread;
            }

            if (threadToJoin != null &&
                threadToJoin.IsAlive &&
                !ReferenceEquals(threadToJoin, Thread.CurrentThread))
            {
                threadToJoin.Join(500);
            }
        }

        private void WaitForReconnectDelay()
        {
            int elapsedMilliseconds = 0;
            while (elapsedMilliseconds < ReconnectDelayMilliseconds)
            {
                if (IsStopRequested())
                {
                    return;
                }

                Thread.Sleep(200);
                elapsedMilliseconds += 200;
            }
        }

        private ushort GetNextPacketIdentifier()
        {
            lock (stateLock)
            {
                if (nextPacketIdentifier <= 0 || nextPacketIdentifier > ushort.MaxValue)
                {
                    nextPacketIdentifier = 1;
                }

                return (ushort)nextPacketIdentifier++;
            }
        }

        private void ClearPendingIncomingQos2()
        {
            lock (pendingIncomingQos2)
            {
                pendingIncomingQos2.Clear();
            }
        }

        private static byte[] BuildFixedHeader(byte fixedHeader, int bodyLength)
        {
            using (MemoryStream buffer = new MemoryStream())
            {
                buffer.WriteByte(fixedHeader);

                int remainingLength = bodyLength;
                do
                {
                    int encodedByte = remainingLength % 128;
                    remainingLength /= 128;
                    if (remainingLength > 0)
                    {
                        encodedByte |= 0x80;
                    }

                    buffer.WriteByte((byte)encodedByte);
                }
                while (remainingLength > 0);

                return buffer.ToArray();
            }
        }

        private static int ReadRemainingLength(Stream stream)
        {
            int multiplier = 1;
            int value = 0;
            int bytesRead = 0;

            while (true)
            {
                int encodedByte = stream.ReadByte();
                if (encodedByte < 0)
                {
                    throw new EndOfStreamException("Cabecalho MQTT incompleto.");
                }

                value += (encodedByte & 0x7F) * multiplier;
                multiplier *= 128;
                bytesRead++;

                if ((encodedByte & 0x80) == 0)
                {
                    return value;
                }

                if (bytesRead >= 4)
                {
                    throw new InvalidOperationException("Remaining length MQTT invalido.");
                }
            }
        }

        private static byte[] ReadExactly(Stream stream, int length)
        {
            byte[] buffer = new byte[length];
            int offset = 0;

            while (offset < length)
            {
                int read = stream.Read(buffer, offset, length - offset);
                if (read <= 0)
                {
                    throw new EndOfStreamException("Conexao MQTT encerrada durante a leitura do pacote.");
                }

                offset += read;
            }

            return buffer;
        }

        private static void WriteString(Stream stream, string value)
        {
            byte[] encoded = Encoding.UTF8.GetBytes(value ?? string.Empty);
            if (encoded.Length > ushort.MaxValue)
            {
                throw new InvalidOperationException("String MQTT excede o tamanho maximo permitido.");
            }

            WriteUInt16(stream, (ushort)encoded.Length);
            stream.Write(encoded, 0, encoded.Length);
        }

        private static string ReadString(byte[] buffer, ref int offset)
        {
            ushort length = ReadUInt16(buffer, ref offset);
            if (offset + length > buffer.Length)
            {
                throw new InvalidOperationException("String MQTT invalida.");
            }

            string value = Encoding.UTF8.GetString(buffer, offset, length);
            offset += length;
            return value;
        }

        private static void WriteUInt16(Stream stream, ushort value)
        {
            stream.WriteByte((byte)(value >> 8));
            stream.WriteByte((byte)(value & 0xFF));
        }

        private static ushort ReadUInt16(byte[] buffer, ref int offset)
        {
            if (offset + 2 > buffer.Length)
            {
                throw new InvalidOperationException("UInt16 MQTT invalido.");
            }

            ushort value = (ushort)((buffer[offset] << 8) | buffer[offset + 1]);
            offset += 2;
            return value;
        }

        private static byte[] BuildPacketIdentifierBody(ushort packetIdentifier)
        {
            return new[]
            {
                (byte)(packetIdentifier >> 8),
                (byte)(packetIdentifier & 0xFF)
            };
        }

        private static bool IsReadTimeout(Exception exception)
        {
            if (exception is IOException ioException &&
                ioException.InnerException is SocketException socketTimeout &&
                socketTimeout.SocketErrorCode == SocketError.TimedOut)
            {
                return true;
            }

            if (exception is SocketException socketException &&
                socketException.SocketErrorCode == SocketError.TimedOut)
            {
                return true;
            }

            return false;
        }

        private static string GetConnAckErrorMessage(byte returnCode)
        {
            switch (returnCode)
            {
                case 1:
                    return "Broker MQTT recusou a conexao: versao de protocolo inaceitavel.";
                case 2:
                    return "Broker MQTT recusou a conexao: identificador do cliente rejeitado.";
                case 3:
                    return "Broker MQTT recusou a conexao: servidor indisponivel.";
                case 4:
                    return "Broker MQTT recusou a conexao: usuario ou senha invalidos.";
                case 5:
                    return "Broker MQTT recusou a conexao: sem autorizacao.";
                default:
                    return $"Broker MQTT recusou a conexao com codigo {returnCode}.";
            }
        }
    }
}
