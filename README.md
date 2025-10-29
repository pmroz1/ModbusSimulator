# Modbus Protocol Simulator

Two .NET 8 console applications for simulating Modbus TCP communication.

## Projects

### ModbusGenerator
A Modbus TCP server that generates and serves data frames.

**Features:**
- TCP server listening on port 502 (standard Modbus port)
- Simulates 100 coils and 100 holding registers
- Auto-generates random data every second
- Supports Modbus function codes:
  - 0x01: Read Coils
  - 0x03: Read Holding Registers
  - 0x05: Write Single Coil
  - 0x06: Write Single Register

**Run:**
```powershell
cd ModbusGenerator
dotnet run
```

### ModbusReader
A Modbus TCP client that reads data from the server.

**Features:**
- Connects to Modbus TCP server
- Reads holding registers and coils every 2 seconds
- Supports write operations (single coil/register)
- Displays real-time data updates

**Run:**
```powershell
cd ModbusReader
dotnet run
```

## Usage

1. Start the generator first:
   ```powershell
   cd ModbusGenerator
   dotnet run
   ```

2. In a new terminal, start the reader:
   ```powershell
   cd ModbusReader
   dotnet run
   ```

## Modbus Protocol Details

### Frame Structure (TCP)
- Transaction ID (2 bytes)
- Protocol ID (2 bytes) - always 0x0000 for Modbus
- Length (2 bytes)
- Unit ID (1 byte)
- Function Code (1 byte)
- Data (variable)

### Supported Function Codes
- **0x01**: Read Coils (digital outputs)
- **0x03**: Read Holding Registers (16-bit values)
- **0x05**: Write Single Coil
- **0x06**: Write Single Register

## Requirements

- .NET 8 SDK
- Windows/Linux/macOS
