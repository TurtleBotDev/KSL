using System;
using System.Collections.Generic;

namespace KSL
{
    // Owned by the sending computer. Never persist messages across stops or scene loads.
    internal sealed class RadioBuffer
    {
        internal sealed class Packet
        {
            internal readonly double Sent;
            internal readonly uint Sender;
            internal readonly string Json;
            internal Packet(double sent,uint sender,string json){Sent=sent;Sender=sender;Json=json;}
        }
        const int PortLimit=32;
        readonly Dictionary<ushort,Packet> newest=new Dictionary<ushort,Packet>();
        readonly Dictionary<ushort,Packet> previous=new Dictionary<ushort,Packet>();
        public void Clear(){newest.Clear();previous.Clear();}
        public void Send(ushort port,double now,uint sender,string json)
        {
            if(newest.TryGetValue(port,out var last)){
                if(now>last.Sent)previous[port]=last;
            }else if(newest.Count>=PortLimit){
                ushort victim=0;double oldest=double.PositiveInfinity;
                foreach(var kv in newest)if(kv.Value.Sent<oldest){oldest=kv.Value.Sent;victim=kv.Key;}
                newest.Remove(victim);previous.Remove(victim);
            }
            newest[port]=new Packet(now,sender,json);
        }
        public Packet Read(ushort port,double now)
        {
            if(!newest.TryGetValue(port,out var p))return null;
            // Publish only completed physics ticks, independent of Unity's vessel order.
            if(p.Sent>=now && !previous.TryGetValue(port,out p))return null;
            return p.Sent<now && now-p.Sent<=2?p:null;
        }
    }
}
