using System.Net;
using System.Net.Sockets;

namespace ModbusGenerator;

class Program
{
    static async Task Main(string[] args)
    {
        Console.WriteLine("=== Modbus Frame Generator ===");
        Console.WriteLine("Starting TCP server on port 502...\n");

        var server = new ModbusServer();
        await server.StartAsync();
    }
}

class ModbusServer
{
    private const int Port = 502;
    private readonly ModbusDataStore _dataStore;
    private TcpListener? _listener;

    public ModbusServer()
    {
        _dataStore = new ModbusDataStore();
    }

    public async Task StartAsync()
    {
        _listener = new TcpListener(IPAddress.Any, Port);
        _listener.Start();
        Console.WriteLine($"Modbus TCP server listening on port {Port}");
        Console.WriteLine("Data simulation running...\n");

        var simulationTask = Task.Run(() => SimulateData());

        while (true)
        {
            try
            {
                var client = await _listener.AcceptTcpClientAsync();
                _ = Task.Run(() => HandleClientAsync(client));
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error accepting client: {ex.Message}");
            }
        }
    }

    private void SimulateData()
    {
        var random = new Random();
        while (true)
        {
            _dataStore.UpdateHoldingRegister(0, (ushort)random.Next(0, 100));
            _dataStore.UpdateHoldingRegister(1, (ushort)random.Next(100, 200));
            _dataStore.UpdateHoldingRegister(2, (ushort)random.Next(200, 300));
            
            _dataStore.UpdateCoil(0, random.Next(0, 2) == 1);
            _dataStore.UpdateCoil(1, random.Next(0, 2) == 1);

            Thread.Sleep(1000);
        }
    }

    private async Task HandleClientAsync(TcpClient client)
    {
        Console.WriteLine($"Client connected: {client.Client.RemoteEndPoint}");
        
        try
        {
            using var stream = client.GetStream();
            var buffer = new byte[260];

            while (client.Connected)
            {
                var bytesRead = await stream.ReadAsync(buffer, 0, buffer.Length);
                if (bytesRead == 0) break;

                var request = buffer[..bytesRead];
                var response = ProcessModbusRequest(request);

                if (response != null)
                {
                    await stream.WriteAsync(response, 0, response.Length);
                    Console.WriteLine($"Request processed: Function code {request[7]}, Response sent: {response.Length} bytes");
                }
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Error handling client: {ex.Message}");
        }
        finally
        {
            client.Close();
            Console.WriteLine("Client disconnected");
        }
    }

    private byte[] ProcessModbusRequest(byte[] request)
    {
        if (request.Length < 8) return Array.Empty<byte>();

        var transactionId = (ushort)((request[0] << 8) | request[1]);
        var protocolId = (ushort)((request[2] << 8) | request[3]);
        var unitId = request[6];
        var functionCode = request[7];

        return functionCode switch
        {
            0x01 => ProcessReadCoils(request, transactionId, unitId),
            0x03 => ProcessReadHoldingRegisters(request, transactionId, unitId),
            0x05 => ProcessWriteSingleCoil(request, transactionId, unitId),
            0x06 => ProcessWriteSingleRegister(request, transactionId, unitId),
            _ => CreateExceptionResponse(transactionId, unitId, functionCode, 0x01)
        };
    }

    private byte[] ProcessReadCoils(byte[] request, ushort transactionId, byte unitId)
    {
        var startAddress = (ushort)((request[8] << 8) | request[9]);
        var quantity = (ushort)((request[10] << 8) | request[11]);

        var coils = _dataStore.ReadCoils(startAddress, quantity);
        var byteCount = (byte)((quantity + 7) / 8);
        
        var response = new List<byte>();
        response.AddRange(BitConverter.GetBytes(transactionId).Reverse());
        response.AddRange(new byte[] { 0x00, 0x00 });
        response.AddRange(BitConverter.GetBytes((ushort)(3 + byteCount)).Reverse());
        response.Add(unitId);
        response.Add(0x01);
        response.Add(byteCount);
        response.AddRange(coils);

        return response.ToArray();
    }

    private byte[] ProcessReadHoldingRegisters(byte[] request, ushort transactionId, byte unitId)
    {
        var startAddress = (ushort)((request[8] << 8) | request[9]);
        var quantity = (ushort)((request[10] << 8) | request[11]);

        var registers = _dataStore.ReadHoldingRegisters(startAddress, quantity);
        var byteCount = (byte)(quantity * 2);
        
        var response = new List<byte>();
        response.AddRange(BitConverter.GetBytes(transactionId).Reverse());
        response.AddRange(new byte[] { 0x00, 0x00 });
        response.AddRange(BitConverter.GetBytes((ushort)(3 + byteCount)).Reverse());
        response.Add(unitId);
        response.Add(0x03);
        response.Add(byteCount);
        
        foreach (var register in registers)
        {
            response.AddRange(BitConverter.GetBytes(register).Reverse());
        }

        return response.ToArray();
    }

    private byte[] ProcessWriteSingleCoil(byte[] request, ushort transactionId, byte unitId)
    {
        var address = (ushort)((request[8] << 8) | request[9]);
        var value = (ushort)((request[10] << 8) | request[11]);
        
        _dataStore.UpdateCoil(address, value == 0xFF00);
        
        return request[..12];
    }

    private byte[] ProcessWriteSingleRegister(byte[] request, ushort transactionId, byte unitId)
    {
        var address = (ushort)((request[8] << 8) | request[9]);
        var value = (ushort)((request[10] << 8) | request[11]);
        
        _dataStore.UpdateHoldingRegister(address, value);
        
        return request[..12];
    }

    private byte[] CreateExceptionResponse(ushort transactionId, byte unitId, byte functionCode, byte exceptionCode)
    {
        var response = new List<byte>();
        response.AddRange(BitConverter.GetBytes(transactionId).Reverse());
        response.AddRange(new byte[] { 0x00, 0x00, 0x00, 0x03 });
        response.Add(unitId);
        response.Add((byte)(functionCode | 0x80));
        response.Add(exceptionCode);
        
        return response.ToArray();
    }
}

class ModbusDataStore
{
    private readonly Dictionary<ushort, bool> _coils;
    private readonly Dictionary<ushort, ushort> _holdingRegisters;
    private readonly object _lock = new();

    public ModbusDataStore()
    {
        _coils = new Dictionary<ushort, bool>();
        _holdingRegisters = new Dictionary<ushort, ushort>();

        for (ushort i = 0; i < 100; i++)
        {
            _coils[i] = false;
            _holdingRegisters[i] = 0;
        }
    }

    public void UpdateCoil(ushort address, bool value)
    {
        lock (_lock)
        {
            _coils[address] = value;
            Console.WriteLine($"[DATA] Coil {address}: {value}");
        }
    }

    public void UpdateHoldingRegister(ushort address, ushort value)
    {
        lock (_lock)
        {
            _holdingRegisters[address] = value;
            Console.WriteLine($"[DATA] Holding Register {address}: {value}");
        }
    }

    public byte[] ReadCoils(ushort startAddress, ushort quantity)
    {
        lock (_lock)
        {
            var byteCount = (quantity + 7) / 8;
            var bytes = new byte[byteCount];

            for (var i = 0; i < quantity; i++)
            {
                var address = (ushort)(startAddress + i);
                if (_coils.TryGetValue(address, out var value) && value)
                {
                    bytes[i / 8] |= (byte)(1 << (i % 8));
                }
            }

            return bytes;
        }
    }

    public ushort[] ReadHoldingRegisters(ushort startAddress, ushort quantity)
    {
        lock (_lock)
        {
            var registers = new ushort[quantity];
            
            for (var i = 0; i < quantity; i++)
            {
                var address = (ushort)(startAddress + i);
                registers[i] = _holdingRegisters.TryGetValue(address, out var value) ? value : (ushort)0;
            }

            return registers;
        }
    }
}
