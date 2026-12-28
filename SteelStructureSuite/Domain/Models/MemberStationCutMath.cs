using System;
using SteelStructureSuite.Domain.Enums;

namespace SteelStructureSuite.Domain.Models
{
    /// <summary>Split at a plane crossing a stock axis. Both retained parts have
    /// independent stock dimensions and complementary native end-cut parameters.</summary>
    internal sealed class MemberStationCutPlan
    {
        public double FirstStockFraction { get; set; }
        public double SecondStartFraction { get; set; }
        public double StationMm { get; set; }
        public double FirstEndYawDeg { get; set; }
        public double FirstEndPitchDeg { get; set; }
        public double SecondStartYawDeg { get; set; }
        public double SecondStartPitchDeg { get; set; }
    }

    internal static class MemberStationCutMath
    {
        private static bool Finite(double v)=>!double.IsNaN(v)&&!double.IsInfinity(v);
        /// <param name="station">Plane crossing coordinate along the original stock axis, mm.</param>
        /// <param name="slopeX">Plane normal dot local H axis / dot member axis.</param>
        /// <param name="slopeY">Plane normal dot local B axis / dot member axis.</param>
        internal static bool TryPlan(SectionProfile section, bool column, double spanOrHeight, double deltaZ,
            double station,double slopeX,double slopeY,
            double oldStartYaw,double oldStartPitch,double oldEndYaw,double oldEndPitch,
            out MemberStationCutPlan plan,out string error,bool requireFirst=true,bool requireSecond=true)
        {
            plan=null;error="";
            if(section==null||!Finite(spanOrHeight)||spanOrHeight<=0||!Finite(deltaZ)||!Finite(station)||!Finite(slopeX)||!Finite(slopeY))
            {error="构件或切面参数无效。";return false;}
            double length=column?spanOrHeight:Math.Sqrt(spanOrHeight*spanOrHeight+deltaZ*deltaZ);
            bool oblique=Math.Abs(slopeX)>1e-10||Math.Abs(slopeY)>1e-10;
            if(!oblique){slopeX=0;slopeY=0;}
            double pitch=Math.Atan(slopeX)*180/Math.PI,yaw=Math.Atan(slopeY)*180/Math.PI;
            if(Math.Abs(pitch)>60||Math.Abs(yaw)>60)
            {error="切面斜角超出 ±60°；不可生成完整互补端面。";return false;}
            double min=0,max=0;
            if(oblique&&!MemberEndCutGeometry.TrySupport(section,slopeX,slopeY,out min,out max))
            {error="当前截面不支持精确斜切（非等截面、组合或尺寸无效）；仍可进行轴向平切。";return false;}
            if(station-max<=0||station-min>=length)
            {error="切面必须完整穿过杆件截面且位于轴向内部。";return false;}
            double a=(station-min)/length,b=(station-max)/length;
            double lower=column?250:50;
            if((requireFirst&&spanOrHeight*a<lower)||(requireSecond&&spanOrHeight*(1-b)<lower))
            {error=$"切后独立{(column?"柱":"杆件")}尺寸低于原生实际下限 {lower} mm；禁止自动加长。";return false;}
            bool oldStart=oldStartYaw!=0||oldStartPitch!=0,oldEnd=oldEndYaw!=0||oldEndPitch!=0;
            if(requireFirst&&(oldStart||oblique)&&!MemberEndCutGeometry.TryPlan(section,length*a,oldStartYaw,oldStartPitch,-yaw,-pitch,out _,out _)
                ||requireSecond&&(oldEnd||oblique)&&!MemberEndCutGeometry.TryPlan(section,length*(1-b),yaw,pitch,oldEndYaw,oldEndPitch,out _,out _))
            {error="切面与既有端切范围相交或端部剩余材料不足。";return false;}
            plan=new MemberStationCutPlan {FirstStockFraction=a,SecondStartFraction=b,StationMm=station,
                FirstEndYawDeg=-yaw,FirstEndPitchDeg=-pitch,SecondStartYawDeg=yaw,SecondStartPitchDeg=pitch};
            return true;
        }
    }
}
