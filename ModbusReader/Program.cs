using System.Net.Sockets;

namespace ModbusReader;

class Program
{
    static async Task Main(string[] args)
    {
        Console.WriteLine("=== Modbus Frame Reader ===");
        Console.WriteLine("Connecting to Modbus server...\n");

        var client = new ModbusClient("127.0.0.1", 502);
        await client.ConnectAndReadAsync();
    }
}

class ModbusClient
{
    private readonly string _host;
    private readonly int _port;
    private TcpClient? _tcpClient;
    private NetworkStream? _stream;
    private ushort _transactionId;

    public ModbusClient(string host, int port)
    {
        _host = host;
        _port = port;
        _transactionId = 0;
    }

    public async Task ConnectAndReadAsync()
    {
        try
        {
            _tcpClient = new TcpClient();
            await _tcpClient.ConnectAsync(_host, _port);
            _stream = _tcpClient.GetStream();
            
            Console.WriteLine($"Connected to {_host}:{_port}");
            Console.WriteLine("Starting to read Modbus data...\n");

            while (true)
            {
                await ReadAllDataAsync();
                await Task.Delay(2000);
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Error: {ex.Message}");
        }
        finally
        {
            _stream?.Close();
            _tcpClient?.Close();
        }
    }

    private async Task ReadAllDataAsync()
    {
        Console.WriteLine($"--- Read Cycle {DateTime.Now:HH:mm:ss} ---");
        
        await ReadHoldingRegistersAsync(0, 3);
        await ReadCoilsAsync(0, 2);
        
        Console.WriteLine();
    }

    private async Task ReadHoldingRegistersAsync(ushort startAddress, ushort quantity)
    {
        var request = BuildModbusRequest(0x03, startAddress, quantity);
        var response = await SendRequestAsync(request);

        if (response != null && response.Length > 9)
        {
            var functionCode = response[7];
            
            if ((functionCode & 0x80) != 0)
            {
                Console.WriteLine($"[ERROR] Exception reading holding registers: {response[8]:X2}");
                return;
            }

            var byteCount = response[8];
            var registerCount = byteCount / 2;
            
            Console.WriteLine($"Holding Registers (Starting at {startAddress}):");
            
            for (var i = 0; i < registerCount; i++)
            {
                var value = (ushort)((response[9 + i * 2] << 8) | response[10 + i * 2]);
                Console.WriteLine($"  Register {startAddress + i}: {value}");
            }
        }
    }

    private async Task ReadCoilsAsync(ushort startAddress, ushort quantity)
    {
        var request = BuildModbusRequest(0x01, startAddress, quantity);
        var response = await SendRequestAsync(request);

        if (response != null && response.Length > 9)
        {
            var functionCode = response[7];
            
            if ((functionCode & 0x80) != 0)
            {
                Console.WriteLine($"[ERROR] Exception reading coils: {response[8]:X2}");
                return;
            }

            var byteCount = response[8];
            
            Console.WriteLine($"Coils (Starting at {startAddress}):");
            
            for (var i = 0; i < quantity; i++)
            {
                var byteIndex = i / 8;
                var bitIndex = i % 8;
                var value = (response[9 + byteIndex] & (1 << bitIndex)) != 0;
                Console.WriteLine($"  Coil {startAddress + i}: {value}");
            }
        }
    }

    public async Task<bool> WriteSingleCoilAsync(ushort address, bool value)
    {
        var request = BuildModbusWriteCoilRequest(address, value);
        var response = await SendRequestAsync(request);
        
        if (response != null && response.Length >= 12)
        {
            Console.WriteLine($"[WRITE] Coil {address} set to {value}");
            return true;
        }
        
        return false;
    }

    public async Task<bool> WriteSingleRegisterAsync(ushort address, ushort value)
    {
        var request = BuildModbusWriteRegisterRequest(address, value);
        var response = await SendRequestAsync(request);
        
        if (response != null && response.Length >= 12)
        {
            Console.WriteLine($"[WRITE] Register {address} set to {value}");
            return true;
        }
        
        return false;
    }

    private byte[] BuildModbusRequest(byte functionCode, ushort startAddress, ushort quantity)
    {
        var transactionId = _transactionId++;
        
        var request = new List<byte>();
        request.AddRange(BitConverter.GetBytes(transactionId).Reverse());
        request.AddRange(new byte[] { 0x00, 0x00 });
        request.AddRange(new byte[] { 0x00, 0x06 });
        request.Add(0x01);
        request.Add(functionCode);
        request.AddRange(BitConverter.GetBytes(startAddress).Reverse());
        request.AddRange(BitConverter.GetBytes(quantity).Reverse());

        return request.ToArray();
    }

    private byte[] BuildModbusWriteCoilRequest(ushort address, bool value)
    {
        var transactionId = _transactionId++;
        var coilValue = value ? (ushort)0xFF00 : (ushort)0x0000;
        
        var request = new List<byte>();
        request.AddRange(BitConverter.GetBytes(transactionId).Reverse());
        request.AddRange(new byte[] { 0x00, 0x00 });
        request.AddRange(new byte[] { 0x00, 0x06 });
        request.Add(0x01);
        request.Add(0x05);
        request.AddRange(BitConverter.GetBytes(address).Reverse());
        request.AddRange(BitConverter.GetBytes(coilValue).Reverse());

        return request.ToArray();
    }

    private byte[] BuildModbusWriteRegisterRequest(ushort address, ushort value)
    {
        var transactionId = _transactionId++;
        
        var request = new List<byte>();
        request.AddRange(BitConverter.GetBytes(transactionId).Reverse());
        request.AddRange(new byte[] { 0x00, 0x00 });
        request.AddRange(new byte[] { 0x00, 0x06 });
        request.Add(0x01);
        request.Add(0x06);
        request.AddRange(BitConverter.GetBytes(address).Reverse());
        request.AddRange(BitConverter.GetBytes(value).Reverse());

        return request.ToArray();
    }

    private async Task<byte[]?> SendRequestAsync(byte[] request)
    {
        if (_stream == null || !_stream.CanWrite)
            return null;

        try
        {
            await _stream.WriteAsync(request, 0, request.Length);
            
            var response = new byte[260];
            var bytesRead = await _stream.ReadAsync(response, 0, response.Length);
            
            if (bytesRead > 0)
            {
                return response[..bytesRead];
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Error sending request: {ex.Message}");
        }

        return null;
    }
}
