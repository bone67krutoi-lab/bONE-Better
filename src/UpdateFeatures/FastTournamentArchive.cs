using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using BepInEx.Core.Logging.Interpolation;
using BepInEx.Logging;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppSystem.Collections.Generic;
using Il2CppSystem.IO;
using Il2CppSystem.Threading;
using MessagePack;

namespace IamgriUpdateFeatures;

internal static class FastTournamentArchive
{
	private static readonly System.Collections.Generic.List<string> injectedChunkKeys = new System.Collections.Generic.List<string>();

	private static readonly System.Collections.Generic.List<(Chunk<DataTournament> chunk, string id)> injectedEntities = new System.Collections.Generic.List<(Chunk<DataTournament>, string)>();

	private static readonly System.Collections.Generic.List<string> injectedIndexKeys = new System.Collections.Generic.List<string>();

	private static MessagePackSerializerOptions? Options => MessagePackStorage._options;

	internal static void Attach(Harmony harmony)
	{
		Plugin.Instance.Log.LogInfo("[FastTournamentArchive] Zero-Harmony safe mode active. No global storage hooks.");
	}

    internal static void VisitSavedEvents(System.Collections.Generic.IEnumerable<string> ids,Action<DataTournament> visit){
        var db=Singleton<DataTournaments>.Instance;
        if(db==null)return;
        db.LoadIndexIfNeeded();
        if(db._indexMap==null)return;
        var missing=new System.Collections.Generic.Dictionary<string,System.Collections.Generic.HashSet<string>>();
        foreach(var id in ids.Distinct()){
            if(!db._indexMap.TryGetValue(id,out var key) || string.IsNullOrEmpty(key))continue;
            if(db._chunks!=null && db._chunks.TryGetValue(key,out var chunk) && chunk?.Entities!=null &&
                chunk.Entities.TryGetValue(id,out var live) && live!=null){visit(live);continue;}
            if(key!=System.IO.Path.GetFileName(key))continue;
            if(!missing.TryGetValue(key,out var set))missing[key]=set=new(StringComparer.Ordinal);
            set.Add(id);
        }
        foreach(var part in missing){
            var path=System.IO.Path.Combine(MessagePackStorage.PATH,SlotController.CurrentSlot,"DataTournament","Tournaments_"+part.Key+".mpack");
            if(!System.IO.File.Exists(path))continue;
            var bytes=System.IO.File.ReadAllBytes(path);
            foreach(var e in Extract(bytes,part.Value)){
                var slice=new byte[e.length];Buffer.BlockCopy(bytes,e.offset,slice,0,e.length);
                var stream=new Il2CppSystem.IO.MemoryStream(new Il2CppStructArray<byte>(slice));
                try{
                    var record=MessagePackSerializer.Deserialize<DataTournament>(stream,Options,CancellationToken.None);
                    if(record?.Id==e.id)visit(record);
                }finally{stream.Close();}
            }
        }
    }
    // Player inspection only needs one archived event. Read it without putting a
    // partial chunk into the game's save cache or scanning other tournament years.
    internal static DataTournament? ReadOne(string id)
    {
        if(string.IsNullOrEmpty(id))return null;
        try {
            var db=Singleton<DataTournaments>.Instance;
            if(db==null)return null;
            db.LoadIndexIfNeeded();
            if(db._indexMap==null || !db._indexMap.TryGetValue(id,out string key) || string.IsNullOrEmpty(key))return null;
            if(db._chunks!=null && db._chunks.TryGetValue(key,out var chunk) && chunk?.Entities!=null &&
                chunk.Entities.TryGetValue(id,out var live))return live;
            if(key!=System.IO.Path.GetFileName(key))return null;
            var file=System.IO.Path.Combine(MessagePackStorage.PATH,SlotController.CurrentSlot,"DataTournament","Tournaments_"+key+".mpack");
            if(!System.IO.File.Exists(file))return null;
            var data=System.IO.File.ReadAllBytes(file);
            foreach(var entry in Extract(data,new System.Collections.Generic.HashSet<string>(StringComparer.Ordinal){id})){
                var slice=new byte[entry.length];
                Buffer.BlockCopy(data,entry.offset,slice,0,slice.Length);
                var stream=new Il2CppSystem.IO.MemoryStream(new Il2CppStructArray<byte>(slice));
                try{
                    var record=MessagePackSerializer.Deserialize<DataTournament>(stream,Options,CancellationToken.None);
                    return record?.Id==id?record:null;
                }finally{stream.Close();}
            }
        }catch(Exception e){IamgriBetter.BetterPlugin.Instance.Log.LogWarning("[Better/Stickers] Tournament details: "+e.Message);}
        return null;
    }

	internal static void Prepare(Il2CppSystem.Collections.Generic.List<StickerPayout>? payouts)
	{
		CleanInjected();
		if (payouts == null || payouts.Count == 0)
		{
			return;
		}
		System.Collections.Generic.HashSet<string> hashSet = new System.Collections.Generic.HashSet<string>();
		for (int i = 0; i < payouts.Count; i++)
		{
			StickerPayout stickerPayout = payouts[i];
			if (stickerPayout != null && !string.IsNullOrEmpty(stickerPayout.TournamentId))
			{
				hashSet.Add(stickerPayout.TournamentId);
			}
		}
		if (hashSet.Count == 0)
		{
			return;
		}
		string pATH = MessagePackStorage.PATH;
		string currentSlot = SlotController.CurrentSlot;
		if (string.IsNullOrEmpty(pATH) || string.IsNullOrEmpty(currentSlot))
		{
			Plugin.Instance.Log.LogWarning("[StickerFastArchive] save root/slot unavailable");
			return;
		}
		string path = System.IO.Path.Combine(pATH, currentSlot, "DataTournament");
		if (!System.IO.Directory.Exists(path))
		{
			return;
		}
		DataTournaments instance = Singleton<DataTournaments>.Instance;
		if (instance == null)
		{
			Plugin.Instance.Log.LogWarning("[StickerFastArchive] DataTournaments.Instance is null");
			return;
		}
		try
		{
			instance.LoadIndexIfNeeded();
		}
		catch
		{
		}
		Stopwatch stopwatch = Stopwatch.StartNew();
		int num = 0;
		foreach (string item4 in from p in System.IO.Directory.EnumerateFiles(path, "Tournaments_*.mpack")
			orderby p
			select p)
		{
			if (hashSet.Count == 0)
			{
				break;
			}
			try
			{
				string fileNameWithoutExtension = System.IO.Path.GetFileNameWithoutExtension(item4);
				string chunkKey = (fileNameWithoutExtension.StartsWith("Tournaments_") ? fileNameWithoutExtension.Substring("Tournaments_".Length) : fileNameWithoutExtension);
				byte[] array = System.IO.File.ReadAllBytes(item4);
				foreach (var item5 in Extract(array, hashSet))
				{
					string item = item5.id;
					int item2 = item5.offset;
					int item3 = item5.length;
					byte[] array2 = new byte[item3];
					Buffer.BlockCopy(array, item2, array2, 0, item3);
					Il2CppSystem.IO.MemoryStream memoryStream = new Il2CppSystem.IO.MemoryStream(new Il2CppStructArray<byte>(array2));
					DataTournament dataTournament = MessagePackSerializer.Deserialize<DataTournament>(memoryStream, Options, CancellationToken.None);
					memoryStream.Close();
					if (dataTournament != null && dataTournament.Id == item)
					{
						InjectTournament(instance, chunkKey, item, dataTournament);
						hashSet.Remove(item);
						num++;
					}
				}
			}
			catch (Exception ex)
			{
				Plugin.Instance.Log.LogWarning("[StickerFastArchive] " + System.IO.Path.GetFileName(item4) + " fallback: " + ex);
			}
		}
		ManualLogSource log = Plugin.Instance.Log;
		bool isEnabled;
		BepInExInfoLogInterpolatedStringHandler bepInExInfoLogInterpolatedStringHandler = new BepInExInfoLogInterpolatedStringHandler(54, 3, out isEnabled);
		if (isEnabled)
		{
			bepInExInfoLogInterpolatedStringHandler.AppendLiteral("[StickerFastArchive] Safe fast-path populated: ");
			bepInExInfoLogInterpolatedStringHandler.AppendFormatted(num);
			bepInExInfoLogInterpolatedStringHandler.AppendLiteral("/");
			bepInExInfoLogInterpolatedStringHandler.AppendFormatted(payouts.Count);
			bepInExInfoLogInterpolatedStringHandler.AppendLiteral(" in ");
			bepInExInfoLogInterpolatedStringHandler.AppendFormatted(stopwatch.ElapsedMilliseconds);
			bepInExInfoLogInterpolatedStringHandler.AppendLiteral("ms");
		}
		log.LogInfo(bepInExInfoLogInterpolatedStringHandler);
	}

	private static void InjectTournament(DataTournaments dt, string chunkKey, string id, DataTournament tournament)
	{
		if (dt._indexMap != null && !dt._indexMap.ContainsKey(id))
		{
			dt._indexMap.Add(id, chunkKey);
			injectedIndexKeys.Add(id);
		}
		if (dt._chunks == null)
		{
			return;
		}
		if (dt._chunks.ContainsKey(chunkKey))
		{
			Chunk<DataTournament> chunk = dt._chunks[chunkKey];
			if (chunk != null && chunk.Entities != null && !chunk.Entities.ContainsKey(id))
			{
				chunk.Entities.Add(id, tournament);
				injectedEntities.Add((chunk, id));
			}
		}
		else
		{
			Chunk<DataTournament> chunk2 = new Chunk<DataTournament>();
			chunk2.Entities = new Il2CppSystem.Collections.Generic.Dictionary<string, DataTournament>();
			chunk2.Entities.Add(id, tournament);
			chunk2.IsDirty = false;
			dt._chunks.Add(chunkKey, chunk2);
			injectedChunkKeys.Add(chunkKey);
		}
	}

	internal static void End()
	{
		CleanInjected();
		Plugin.Instance.Log.LogInfo("[StickerFastArchive] Safe clean complete; native storage unpolluted");
	}

	private static void CleanInjected()
	{
		try
		{
			DataTournaments instance = Singleton<DataTournaments>.Instance;
			if (instance == null)
			{
				return;
			}
			if (instance._chunks != null)
			{
				foreach (string injectedChunkKey in injectedChunkKeys)
				{
					instance._chunks.Remove(injectedChunkKey);
				}
				foreach (var (chunk, key) in injectedEntities)
				{
					chunk.Entities?.Remove(key);
				}
			}
			if (instance._indexMap == null)
			{
				return;
			}
			foreach (string injectedIndexKey in injectedIndexKeys)
			{
				instance._indexMap.Remove(injectedIndexKey);
			}
		}
		catch (Exception ex)
		{
			Plugin.Instance.Log.LogWarning("[StickerFastArchive] CleanInjected warning: " + ex.Message);
		}
		finally
		{
			injectedChunkKeys.Clear();
			injectedEntities.Clear();
			injectedIndexKeys.Clear();
		}
	}

	private static System.Collections.Generic.IEnumerable<(string id, int offset, int length)> Extract(byte[] bytes, System.Collections.Generic.HashSet<string> wanted)
	{
		Span<byte> span = bytes.AsSpan();
		int pos = 0;
		int num = ReadMapCount(span, ref pos);
		System.Collections.Generic.List<(string, int, int)> list = new System.Collections.Generic.List<(string, int, int)>();
		for (int i = 0; i < num; i++)
		{
			string text = ReadString(span, ref pos);
			int num2 = pos;
			Skip(span, ref pos, 0);
			if (wanted.Contains(text))
			{
				list.Add((text, num2, pos - num2));
				if(list.Count==wanted.Count)break;
			}
		}
		return list;
	}

	private static int ReadMapCount(ReadOnlySpan<byte> data, ref int pos)
	{
		byte b = data[pos++];
		if ((b & 0xF0) == 128)
		{
			return b & 0xF;
		}
		return b switch
		{
			222 => Read16(data, ref pos), 
			223 => Read32(data, ref pos), 
			_ => throw new System.IO.InvalidDataException("Expected MessagePack map"), 
		};
	}

	private static string ReadString(ReadOnlySpan<byte> data, ref int pos)
	{
		byte b = data[pos++];
		int num = (((b & 0xE0) == 160) ? (b & 0x1F) : (b switch
		{
			217 => data[pos++], 
			218 => Read16(data, ref pos), 
			219 => Read32(data, ref pos), 
			_ => throw new System.IO.InvalidDataException("Expected MessagePack string"), 
		}));
		string @string = Encoding.UTF8.GetString(data.Slice(pos, num));
		pos += num;
		return @string;
	}

	private static int Read16(ReadOnlySpan<byte> data, ref int pos)
	{
		ushort result = BinaryPrimitives.ReadUInt16BigEndian(data.Slice(pos, 2));
		pos += 2;
		return result;
	}

	private static int Read32(ReadOnlySpan<byte> data, ref int pos)
	{
		int result = BinaryPrimitives.ReadInt32BigEndian(data.Slice(pos, 4));
		pos += 4;
		return result;
	}

	private static void Skip(ReadOnlySpan<byte> data, ref int pos, int depth)
	{
		if (depth > 128)
		{
			throw new System.IO.InvalidDataException("MessagePack nesting too deep");
		}
		byte b = data[pos++];
		bool flag = b <= 127 || b >= 224;
		if (!flag)
		{
			bool flag2 = ((b == 192 || (uint)(b - 194) <= 1u) ? true : false);
			flag = flag2;
		}
		if (flag)
		{
			return;
		}
		if ((b & 0xE0) == 160)
		{
			pos += b & 0x1F;
			return;
		}
		if ((b & 0xF0) == 144)
		{
			SkipMany(data, ref pos, b & 0xF, depth);
			return;
		}
		if ((b & 0xF0) == 128)
		{
			SkipMany(data, ref pos, (b & 0xF) * 2, depth);
			return;
		}
		switch (b)
		{
		case 196:
		case 217:
			pos += 1 + data[pos];
			break;
		case 197:
		case 218:
		{
			int num4 = Read16(data, ref pos);
			pos += num4;
			break;
		}
		case 198:
		case 219:
		{
			int num3 = Read32(data, ref pos);
			pos += num3;
			break;
		}
		case 199:
		{
			byte b2 = data[pos++];
			pos += 1 + b2;
			break;
		}
		case 200:
		{
			int num2 = Read16(data, ref pos);
			pos += 1 + num2;
			break;
		}
		case 201:
		{
			int num = Read32(data, ref pos);
			pos += 1 + num;
			break;
		}
		case 202:
		case 206:
		case 210:
			pos += 4;
			break;
		case 203:
		case 207:
		case 211:
			pos += 8;
			break;
		case 204:
		case 208:
			pos++;
			break;
		case 205:
		case 209:
			pos += 2;
			break;
		case 212:
			pos += 2;
			break;
		case 213:
			pos += 3;
			break;
		case 214:
			pos += 5;
			break;
		case 215:
			pos += 9;
			break;
		case 216:
			pos += 17;
			break;
		case 220:
			SkipMany(data, ref pos, Read16(data, ref pos), depth);
			break;
		case 221:
			SkipMany(data, ref pos, Read32(data, ref pos), depth);
			break;
		case 222:
			SkipMany(data, ref pos, Read16(data, ref pos) * 2, depth);
			break;
		case 223:
			SkipMany(data, ref pos, Read32(data, ref pos) * 2, depth);
			break;
		default:
			throw new System.IO.InvalidDataException("Unknown MessagePack token " + b.ToString("X2"));
		}
	}

	private static void SkipMany(ReadOnlySpan<byte> data, ref int pos, int count, int depth)
	{
		for (int i = 0; i < count; i++)
		{
			Skip(data, ref pos, depth + 1);
		}
	}
}

