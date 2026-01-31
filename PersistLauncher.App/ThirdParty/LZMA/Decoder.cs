/*  LZMA SDK (public domain) - minimal decoder subset for managed decompression.
    This is a trimmed version suitable for decoding .lzma streams with properties header. */
using System;
using System.IO;

namespace SevenZip.Compression.LZMA
{
    public class Decoder
    {
        readonly BitTreeDecoder[] m_PosSlotDecoder = new BitTreeDecoder[Base.kNumLenToPosStates];
        readonly RangeCoder.Decoder m_RangeDecoder = new RangeCoder.Decoder();
        readonly BitDecoder[] m_IsMatchDecoders = new BitDecoder[Base.kNumStates << Base.kNumPosStatesBitsMax];
        readonly BitDecoder[] m_IsRepDecoders = new BitDecoder[Base.kNumStates];
        readonly BitDecoder[] m_IsRepG0Decoders = new BitDecoder[Base.kNumStates];
        readonly BitDecoder[] m_IsRepG1Decoders = new BitDecoder[Base.kNumStates];
        readonly BitDecoder[] m_IsRepG2Decoders = new BitDecoder[Base.kNumStates];
        readonly BitDecoder[] m_IsRep0LongDecoders = new BitDecoder[Base.kNumStates << Base.kNumPosStatesBitsMax];
        readonly BitTreeDecoder[] m_PosDecoders = new BitTreeDecoder[Base.kNumFullDistances - Base.kEndPosModelIndex];
        readonly BitTreeDecoder m_PosAlignDecoder = new BitTreeDecoder(Base.kNumAlignBits);
        readonly LenDecoder m_LenDecoder = new LenDecoder();
        readonly LenDecoder m_RepLenDecoder = new LenDecoder();
        readonly LiteralDecoder m_LiteralDecoder = new LiteralDecoder();
        readonly OutWindow m_OutWindow = new OutWindow();

        uint m_DictionarySize;
        uint m_DictionarySizeCheck;
        uint m_PosStateMask;

        public Decoder()
        {
            for (int i = 0; i < Base.kNumLenToPosStates; i++)
                m_PosSlotDecoder[i] = new BitTreeDecoder(Base.kNumPosSlotBits);
            for (int i = 0; i < Base.kNumFullDistances - Base.kEndPosModelIndex; i++)
                m_PosDecoders[i] = new BitTreeDecoder(Base.kNumPosSlotBits - 1);
        }

        public void SetDecoderProperties(byte[] properties)
        {
            if (properties.Length < 5) throw new InvalidDataException("LZMA properties too short");
            int lc = properties[0] % 9;
            int remainder = properties[0] / 9;
            int lp = remainder % 5;
            int pb = remainder / 5;
            if (pb > Base.kNumPosStatesBitsMax) throw new InvalidDataException("Invalid pb");
            uint dicSize = 0;
            for (int i = 0; i < 4; i++)
                dicSize += (uint)(properties[1 + i] << (i * 8));
            SetLiteralProperties(lp, lc);
            SetPosBitsProperties(pb);
            SetDictionarySize(dicSize);
        }

        void SetDictionarySize(uint dictionarySize)
        {
            if (m_DictionarySize != dictionarySize)
            {
                m_DictionarySize = dictionarySize;
                m_DictionarySizeCheck = Math.Max(m_DictionarySize, 1);
                m_OutWindow.Create(Math.Max(m_DictionarySizeCheck, (1 << 12)));
            }
        }

        void SetLiteralProperties(int lp, int lc)
        {
            m_LiteralDecoder.Create(lp, lc);
        }

        void SetPosBitsProperties(int pb)
        {
            uint numPosStates = (uint)1 << pb;
            m_LenDecoder.Create(numPosStates);
            m_RepLenDecoder.Create(numPosStates);
            m_PosStateMask = numPosStates - 1;
        }

        public void Code(Stream inStream, Stream outStream, long inSize, long outSize, object? progress)
        {
            m_RangeDecoder.Init(inStream);
            m_OutWindow.Init(outStream, false);

            for (uint i = 0; i < Base.kNumStates; i++)
            {
                m_IsRepDecoders[i].Init();
                m_IsRepG0Decoders[i].Init();
                m_IsRepG1Decoders[i].Init();
                m_IsRepG2Decoders[i].Init();
            }
            for (uint i = 0; i < Base.kNumStates << Base.kNumPosStatesBitsMax; i++)
            {
                m_IsMatchDecoders[i].Init();
                m_IsRep0LongDecoders[i].Init();
            }
            for (uint i = 0; i < Base.kNumLenToPosStates; i++)
                m_PosSlotDecoder[i].Init();
            for (uint i = 0; i < Base.kNumFullDistances - Base.kEndPosModelIndex; i++)
                m_PosDecoders[i].Init();
            m_PosAlignDecoder.Init();
            m_LenDecoder.Init();
            m_RepLenDecoder.Init();
            m_LiteralDecoder.Init();

            uint state = 0;
            uint rep0 = 0, rep1 = 0, rep2 = 0, rep3 = 0;

            long nowPos64 = 0;
            byte prevByte = 0;
            while (outSize < 0 || nowPos64 < outSize)
            {
                uint posState = (uint)nowPos64 & m_PosStateMask;
                if (m_IsMatchDecoders[(state << Base.kNumPosStatesBitsMax) + posState].Decode(m_RangeDecoder) == 0)
                {
                    var decoder2 = m_LiteralDecoder.GetDecoder((uint)nowPos64, prevByte);
                    if (state >= Base.kNumLitStates)
                        prevByte = decoder2.DecodeWithMatchByte(m_RangeDecoder, m_OutWindow.GetByte(rep0));
                    else
                        prevByte = decoder2.DecodeNormal(m_RangeDecoder);
                    m_OutWindow.PutByte(prevByte);
                    state = Base.StateUpdateChar(state);
                    nowPos64++;
                }
                else
                {
                    uint len;
                    if (m_IsRepDecoders[state].Decode(m_RangeDecoder) == 1)
                    {
                        if (m_IsRepG0Decoders[state].Decode(m_RangeDecoder) == 0)
                        {
                            if (m_IsRep0LongDecoders[(state << Base.kNumPosStatesBitsMax) + posState].Decode(m_RangeDecoder) == 0)
                            {
                                state = Base.StateUpdateShortRep(state);
                                prevByte = m_OutWindow.GetByte(rep0);
                                m_OutWindow.PutByte(prevByte);
                                nowPos64++;
                                continue;
                            }
                        }
                        else
                        {
                            uint dist;
                            if (m_IsRepG1Decoders[state].Decode(m_RangeDecoder) == 0)
                                dist = rep1;
                            else
                            {
                                if (m_IsRepG2Decoders[state].Decode(m_RangeDecoder) == 0)
                                    dist = rep2;
                                else
                                {
                                    dist = rep3;
                                    rep3 = rep2;
                                }
                                rep2 = rep1;
                            }
                            rep1 = rep0;
                            rep0 = dist;
                        }
                        len = m_RepLenDecoder.Decode(m_RangeDecoder, posState) + Base.kMatchMinLen;
                        state = Base.StateUpdateRep(state);
                    }
                    else
                    {
                        rep3 = rep2; rep2 = rep1; rep1 = rep0;
                        len = Base.kMatchMinLen + m_LenDecoder.Decode(m_RangeDecoder, posState);
                        state = Base.StateUpdateMatch(state);
                        uint posSlot = m_PosSlotDecoder[Base.GetLenToPosState(len)].Decode(m_RangeDecoder);
                        if (posSlot >= Base.kStartPosModelIndex)
                        {
                            int numDirectBits = (int)((posSlot >> 1) - 1);
                            rep0 = (2 | (posSlot & 1));
                            if (posSlot < Base.kEndPosModelIndex)
                                rep0 <<= numDirectBits;
                            else
                            {
                                rep0 <<= numDirectBits;
                                rep0 += m_RangeDecoder.DecodeDirectBits(numDirectBits - Base.kNumAlignBits) << Base.kNumAlignBits;
                                rep0 += m_PosAlignDecoder.ReverseDecode(m_RangeDecoder);
                            }
                            if (posSlot < Base.kEndPosModelIndex)
                                rep0 += m_PosDecoders[posSlot - Base.kStartPosModelIndex].ReverseDecode(m_RangeDecoder);
                        }
                        else
                            rep0 = posSlot;
                    }

                    if (rep0 >= nowPos64 || rep0 >= m_DictionarySizeCheck)
                        throw new InvalidDataException("Invalid rep0");

                    m_OutWindow.CopyBlock(rep0, len);
                    nowPos64 += len;
                    prevByte = m_OutWindow.GetByte(0);
                }
            }
            m_OutWindow.Flush();
        }

        class LenDecoder
        {
            readonly BitDecoder m_Choice = new BitDecoder();
            readonly BitDecoder m_Choice2 = new BitDecoder();
            BitTreeDecoder[] m_LowCoder = Array.Empty<BitTreeDecoder>();
            BitTreeDecoder[] m_MidCoder = Array.Empty<BitTreeDecoder>();
            BitTreeDecoder m_HighCoder = new BitTreeDecoder(Base.kNumHighLenBits);
            uint m_NumPosStates;

            public void Create(uint numPosStates)
            {
                for (uint posState = m_NumPosStates; posState < numPosStates; posState++)
                {
                    // resized below
                }
                m_NumPosStates = numPosStates;
                m_LowCoder = new BitTreeDecoder[numPosStates];
                m_MidCoder = new BitTreeDecoder[numPosStates];
                for (uint i = 0; i < numPosStates; i++)
                {
                    m_LowCoder[i] = new BitTreeDecoder(Base.kNumLowLenBits);
                    m_MidCoder[i] = new BitTreeDecoder(Base.kNumMidLenBits);
                }
            }

            public void Init()
            {
                m_Choice.Init();
                m_Choice2.Init();
                for (uint posState = 0; posState < m_NumPosStates; posState++)
                {
                    m_LowCoder[posState].Init();
                    m_MidCoder[posState].Init();
                }
                m_HighCoder.Init();
            }

            public uint Decode(RangeCoder.Decoder rangeDecoder, uint posState)
            {
                if (m_Choice.Decode(rangeDecoder) == 0)
                    return m_LowCoder[posState].Decode(rangeDecoder);
                if (m_Choice2.Decode(rangeDecoder) == 0)
                    return Base.kNumLowLenSymbols + m_MidCoder[posState].Decode(rangeDecoder);
                return Base.kNumLowLenSymbols + Base.kNumMidLenSymbols + m_HighCoder.Decode(rangeDecoder);
            }
        }

        class LiteralDecoder
        {
            Decoder2[] m_Coders = Array.Empty<Decoder2>();
            int m_NumPrevBits;
            int m_NumPosBits;
            uint m_PosMask;

            public void Create(int numPosBits, int numPrevBits)
            {
                if (m_Coders.Length != (1 << (numPosBits + numPrevBits)))
                    m_Coders = new Decoder2[1 << (numPosBits + numPrevBits)];
                m_NumPrevBits = numPrevBits;
                m_NumPosBits = numPosBits;
                m_PosMask = (uint)((1 << numPosBits) - 1);
            }

            public void Init()
            {
                int numStates = 1 << (m_NumPrevBits + m_NumPosBits);
                for (int i = 0; i < numStates; i++)
                    m_Coders[i].Init();
            }

            public Decoder2 GetDecoder(uint pos, byte prevByte)
            {
                return m_Coders[((pos & m_PosMask) << m_NumPrevBits) + (uint)(prevByte >> (8 - m_NumPrevBits))];
            }

            public struct Decoder2
            {
                BitDecoder[] m_Decoders;

                public void Init()
                {
                    if (m_Decoders == null) m_Decoders = new BitDecoder[0x300];
                    for (int i = 0; i < 0x300; i++) m_Decoders[i].Init();
                }

                public byte DecodeNormal(RangeCoder.Decoder rangeDecoder)
                {
                    uint symbol = 1;
                    do
                        symbol = (symbol << 1) | m_Decoders[symbol].Decode(rangeDecoder);
                    while (symbol < 0x100);
                    return (byte)symbol;
                }

                public byte DecodeWithMatchByte(RangeCoder.Decoder rangeDecoder, byte matchByte)
                {
                    uint symbol = 1;
                    do
                    {
                        uint matchBit = (uint)(matchByte >> 7) & 1;
                        matchByte <<= 1;
                        uint bit = m_Decoders[((1 + matchBit) << 8) + symbol].Decode(rangeDecoder);
                        symbol = (symbol << 1) | bit;
                        if (matchBit != bit)
                        {
                            while (symbol < 0x100)
                                symbol = (symbol << 1) | m_Decoders[symbol].Decode(rangeDecoder);
                            break;
                        }
                    }
                    while (symbol < 0x100);
                    return (byte)symbol;
                }
            }
        }
    }

    internal static class Base
    {
        public const int kNumRepDistances = 4;
        public const int kNumStates = 12;
        public const int kNumPosSlotBits = 6;
        public const int kDicLogSizeMin = 0;
        public const int kNumLenToPosStates = 4;
        public const int kNumAlignBits = 4;
        public const uint kAlignTableSize = 1 << kNumAlignBits;
        public const uint kMatchMinLen = 2;
        public const int kNumPosStatesBitsMax = 4;
        public const uint kNumPosStatesMax = (1 << kNumPosStatesBitsMax);
        public const int kNumLowLenBits = 3;
        public const int kNumMidLenBits = 3;
        public const int kNumHighLenBits = 8;
        public const uint kNumLowLenSymbols = 1 << kNumLowLenBits;
        public const uint kNumMidLenSymbols = 1 << kNumMidLenBits;
        public const uint kNumLenSymbols = kNumLowLenSymbols + kNumMidLenSymbols + (1 << kNumHighLenBits);
        public const uint kStartPosModelIndex = 4;
        public const uint kEndPosModelIndex = 14;
        public const uint kNumFullDistances = 1 << (int)(kEndPosModelIndex / 2);

        public const uint kNumLitStates = 7;

        public static uint StateUpdateChar(uint index)
        {
            if (index < 4) return 0;
            if (index < 10) return index - 3;
            return index - 6;
        }
        public static uint StateUpdateMatch(uint index) => (uint)(index < 7 ? 7 : 10);
        public static uint StateUpdateRep(uint index) => (uint)(index < 7 ? 8 : 11);
        public static uint StateUpdateShortRep(uint index) => (uint)(index < 7 ? 9 : 11);

        public static uint GetLenToPosState(uint len)
        {
            len -= kMatchMinLen;
            if (len < kNumLenToPosStates) return len;
            return kNumLenToPosStates - 1;
        }
    }

    internal struct BitDecoder
    {
        const int kNumBitModelTotalBits = 11;
        const uint kBitModelTotal = (1 << kNumBitModelTotalBits);
        const int kNumMoveBits = 5;
        uint Prob;

        public void Init() => Prob = kBitModelTotal >> 1;

        public uint Decode(RangeCoder.Decoder rangeDecoder)
        {
            uint bound = (rangeDecoder.Range >> kNumBitModelTotalBits) * Prob;
            if (rangeDecoder.Code < bound)
            {
                rangeDecoder.Range = bound;
                Prob += (kBitModelTotal - Prob) >> kNumMoveBits;
                if (rangeDecoder.Range < RangeCoder.Decoder.kTopValue)
                {
                    rangeDecoder.Code = (rangeDecoder.Code << 8) | (byte)rangeDecoder.Stream.ReadByte();
                    rangeDecoder.Range <<= 8;
                }
                return 0;
            }
            else
            {
                rangeDecoder.Range -= bound;
                rangeDecoder.Code -= bound;
                Prob -= (Prob) >> kNumMoveBits;
                if (rangeDecoder.Range < RangeCoder.Decoder.kTopValue)
                {
                    rangeDecoder.Code = (rangeDecoder.Code << 8) | (byte)rangeDecoder.Stream.ReadByte();
                    rangeDecoder.Range <<= 8;
                }
                return 1;
            }
        }
    }

    internal class BitTreeDecoder
    {
        readonly BitDecoder[] Models;
        readonly int NumBitLevels;

        public BitTreeDecoder(int numBitLevels)
        {
            NumBitLevels = numBitLevels;
            Models = new BitDecoder[1 << numBitLevels];
        }

        public void Init()
        {
            for (uint i = 1; i < (1 << NumBitLevels); i++)
                Models[i].Init();
        }

        public uint Decode(RangeCoder.Decoder rangeDecoder)
        {
            uint m = 1;
            for (int bitIndex = NumBitLevels; bitIndex > 0; bitIndex--)
                m = (m << 1) + Models[m].Decode(rangeDecoder);
            return m - (uint)(1 << NumBitLevels);
        }

        public uint ReverseDecode(RangeCoder.Decoder rangeDecoder)
        {
            uint m = 1;
            uint symbol = 0;
            for (int bitIndex = 0; bitIndex < NumBitLevels; bitIndex++)
            {
                uint bit = Models[m].Decode(rangeDecoder);
                m <<= 1;
                m += bit;
                symbol |= (bit << bitIndex);
            }
            return symbol;
        }
    }

    internal class OutWindow
    {
        byte[] _buffer = Array.Empty<byte>();
        uint _pos;
        uint _windowSize;
        uint _streamPos;
        Stream? _stream;

        public void Create(uint windowSize)
        {
            if (_windowSize != windowSize)
                _buffer = new byte[windowSize];
            _windowSize = windowSize;
            _pos = 0;
            _streamPos = 0;
        }

        public void Init(Stream stream, bool solid)
        {
            ReleaseStream();
            _stream = stream;
            if (!solid)
            {
                _streamPos = 0;
                _pos = 0;
            }
        }

        public void ReleaseStream() => _stream = null;

        public void Flush()
        {
            uint size = _pos - _streamPos;
            if (size == 0) return;
            _stream!.Write(_buffer, (int)_streamPos, (int)size);
            if (_pos >= _windowSize) _pos = 0;
            _streamPos = _pos;
        }

        public void PutByte(byte b)
        {
            _buffer[_pos++] = b;
            if (_pos >= _windowSize) Flush();
        }

        public byte GetByte(uint distance)
        {
            uint pos = _pos - distance - 1;
            if (pos >= _windowSize) pos += _windowSize;
            return _buffer[pos];
        }

        public void CopyBlock(uint distance, uint len)
        {
            uint pos = _pos - distance - 1;
            if (pos >= _windowSize) pos += _windowSize;
            for (; len > 0; len--)
            {
                if (pos >= _windowSize) pos = 0;
                _buffer[_pos++] = _buffer[pos++];
                if (_pos >= _windowSize) Flush();
            }
        }
    }
}

namespace SevenZip.Compression.RangeCoder
{
    using System.IO;

    internal class Decoder
    {
        public const uint kTopValue = 1 << 24;

        public Stream Stream = Stream.Null;
        public uint Range;
        public uint Code;

        public void Init(Stream stream)
        {
            Stream = stream;
            Code = 0;
            Range = 0xFFFFFFFF;
            for (int i = 0; i < 5; i++)
                Code = (Code << 8) | (byte)Stream.ReadByte();
        }

        public uint DecodeDirectBits(int numTotalBits)
        {
            uint result = 0;
            for (int i = numTotalBits; i > 0; i--)
            {
                Range >>= 1;
                uint t = (Code - Range) >> 31;
                Code -= Range & (t - 1);
                result = (result << 1) | (1 - t);

                if (Range < kTopValue)
                {
                    Code = (Code << 8) | (byte)Stream.ReadByte();
                    Range <<= 8;
                }
            }
            return result;
        }
    }
}
