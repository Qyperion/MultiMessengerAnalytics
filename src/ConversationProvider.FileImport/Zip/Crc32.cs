using System.Buffers.Binary;

namespace MultiMessengerAnalytics.ConversationProvider.FileImport.Zip;

/// <summary>The checksum a ZIP archive keeps of each entry's content, taken in as the content goes by.</summary>
internal struct Crc32
{
    private const uint Polynomial = 0xEDB88320;
    private const int BytesPerStep = 8;

    // Eight bytes a step instead of one: the media of a large archive goes through here whole.
    private static readonly uint[] Table = BuildTable();

    private uint _value;

    public readonly uint Value => _value;

    public void Append(ReadOnlySpan<byte> data)
    {
        var table = Table;
        var crc = ~_value;

        while (data.Length >= BytesPerStep)
        {
            var low = BinaryPrimitives.ReadUInt32LittleEndian(data) ^ crc;
            var high = BinaryPrimitives.ReadUInt32LittleEndian(data[4..]);
            crc = table[(7 * 256) + (int)(low & 0xFF)]
                ^ table[(6 * 256) + (int)((low >> 8) & 0xFF)]
                ^ table[(5 * 256) + (int)((low >> 16) & 0xFF)]
                ^ table[(4 * 256) + (int)(low >> 24)]
                ^ table[(3 * 256) + (int)(high & 0xFF)]
                ^ table[(2 * 256) + (int)((high >> 8) & 0xFF)]
                ^ table[(1 * 256) + (int)((high >> 16) & 0xFF)]
                ^ table[(int)(high >> 24)];
            data = data[BytesPerStep..];
        }

        foreach (var value in data)
            crc = table[(int)((crc ^ value) & 0xFF)] ^ (crc >> 8);

        _value = ~crc;
    }

    private static uint[] BuildTable()
    {
        var table = new uint[BytesPerStep * 256];
        for (uint index = 0; index < 256; index++)
        {
            var crc = index;
            for (var bit = 0; bit < 8; bit++)
                crc = (crc & 1) != 0 ? (crc >> 1) ^ Polynomial : crc >> 1;

            table[index] = crc;
        }

        for (var index = 0; index < 256; index++)
        {
            for (var step = 1; step < BytesPerStep; step++)
            {
                var previous = table[((step - 1) * 256) + index];
                table[(step * 256) + index] = table[(int)(previous & 0xFF)] ^ (previous >> 8);
            }
        }

        return table;
    }
}
