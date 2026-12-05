import argparse
import socket
import struct
import wave
from pathlib import Path

SAMPLE_RATE = 48_000
CHANNELS = 2
SAMPLE_WIDTH = 2
HEADER_SIZE = 4
PAYLOAD_SIZE = 960
DEFAULT_HOST = "127.0.0.1"
DEFAULT_PORT = 5005


def main() -> None:
    parser = argparse.ArgumentParser(
        description="Receive the CardputerAdv Wi-Fi Speaker UDP loopback test."
    )
    parser.add_argument("--host", default=DEFAULT_HOST)
    parser.add_argument("--port", type=int, default=DEFAULT_PORT)
    parser.add_argument(
        "--output",
        default="udp_received.wav",
        help="Output WAV path (default: udp_received.wav)",
    )
    args = parser.parse_args()

    output_path = Path(args.output)
    received_packets = 0
    received_bytes = 0
    expected_sequence = None

    print("====================================")
    print(" CardputerAdv Wi-Fi Speaker")
    print(" Python UDP Receiver Test")
    print("====================================")
    print(f"Listening : {args.host}:{args.port}")
    print(f"Output    : {output_path.resolve()}")
    print("Press Ctrl+C to stop and save the WAV.")
    print()

    with socket.socket(socket.AF_INET, socket.SOCK_DGRAM) as sock:
        sock.bind((args.host, args.port))
        try:
            with wave.open(str(output_path), "wb") as wav_file:
                wav_file.setnchannels(CHANNELS)
                wav_file.setsampwidth(SAMPLE_WIDTH)
                wav_file.setframerate(SAMPLE_RATE)

                while True:
                    datagram, address = sock.recvfrom(2048)
                    if len(datagram) < HEADER_SIZE:
                        print(f"Ignored short packet from {address}")
                        continue

                    sequence = struct.unpack_from("<I", datagram, 0)[0]
                    payload = datagram[HEADER_SIZE:]

                    if len(payload) == 0 or len(payload) % (CHANNELS * SAMPLE_WIDTH) != 0:
                        print(
                            f"Ignored invalid payload: seq={sequence}, "
                            f"bytes={len(payload)}"
                        )
                        continue

                    if expected_sequence is not None and sequence != expected_sequence:
                        print(
                            f"Sequence warning: expected {expected_sequence}, "
                            f"received {sequence}"
                        )

                    expected_sequence = (sequence + 1) & 0xFFFFFFFF
                    wav_file.writeframesraw(payload)

                    received_packets += 1
                    received_bytes += len(payload)

                    if received_packets % 100 == 0:
                        print(
                            f"Packets: {received_packets:,} | "
                            f"Audio: {received_bytes:,} bytes | "
                            f"Last seq: {sequence}"
                        )
        except KeyboardInterrupt:
            print("\nStopping receiver...")

    print("[Finished]")
    print(f"Packets received : {received_packets:,}")
    print(f"Audio bytes      : {received_bytes:,}")
    print(f"Saved WAV        : {output_path.resolve()}")


if __name__ == "__main__":
    main()
