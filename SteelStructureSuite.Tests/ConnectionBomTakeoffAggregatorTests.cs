using System;
using System.Collections.Generic;
using System.Linq;
using SteelStructureSuite.Domain.Connection;
using SteelStructureSuite.Domain.Models;
using SteelStructureSuite.Services.Connection;
using SteelStructureSuite.Services.Takeoff;
using Xunit;

namespace SteelStructureSuite.Tests
{
    public sealed class ConnectionBomTakeoffAggregatorTests
    {
        [Fact]
        public void ParseXDataTokens_ShouldParseStandardBuilderTokensAndBareMaxEta()
        {
            var tokens = new List<string>
            {
                "STEEL_CONN",
                "ConnectionId=JD-01",
                "ConnectionType=BeamColumnEndPlateMoment",
                "MainHandle=1A2B",
                "SecondaryHandle=3C4D",
                "0.7825"
            };

            ConnectionXDataRecord rec = ConnectionBomTakeoffAggregator.ParseXDataTokens(tokens);

            Assert.NotNull(rec);
            Assert.Equal("JD-01", rec.ConnectionId);
            Assert.Equal("BeamColumnEndPlateMoment", rec.ConnectionType);
            Assert.Equal("1A2B", rec.MainHandle);
            Assert.Equal("3C4D", rec.SecondaryHandle);
            Assert.Equal(0.7825, rec.MaxEta, 4);
        }

        [Fact]
        public void ParseXDataTokens_ShouldParseExtendedHardwareFieldsSafely()
        {
            var tokens = new List<string>
            {
                "ConnectionId=JD-09",
                "ConnectionType=ColumnBasePlate",
                "MainHandle=A10",
                "SecondaryHandle=B20",
                "PlateGrade=Q355",
                "PlateThicknessMm=24",
                "PlateWeightKg=68.45",
                "BoltSpec=M24x600 AnchorQ355",
                "BoltCount=4",
                "BoltWeightKg=12.8",
                "MaxEta=0.64"
            };

            ConnectionXDataRecord rec = ConnectionBomTakeoffAggregator.ParseXDataTokens(tokens);

            Assert.NotNull(rec);
            Assert.Equal("JD-09", rec.ConnectionId);
            Assert.Equal("Q355", rec.PlateGrade);
            Assert.Equal(24.0, rec.PlateThicknessMm, 3);
            Assert.Equal(68.45, rec.PlateWeightKg, 3);
            Assert.Equal("M24x600 AnchorQ355", rec.BoltSpec);
            Assert.Equal(4, rec.BoltCount);
            Assert.Equal(12.8, rec.BoltWeightKg, 3);
            Assert.Equal(0.64, rec.MaxEta, 4);
        }

        [Fact]
        public void ParseXDataTokens_ShouldReturnNullForEmptyOrUnrecognizedTokens()
        {
            Assert.Null(ConnectionBomTakeoffAggregator.ParseXDataTokens(null));
            Assert.Null(ConnectionBomTakeoffAggregator.ParseXDataTokens(new List<string>()));
            Assert.Null(ConnectionBomTakeoffAggregator.ParseXDataTokens(new List<string> { "STEEL_CONN", "   ", "UnknownKey=123" }));
        }

        [Fact]
        public void AggregateFromXDataRecords_ShouldDeduplicateByConnectionIdAndGroupPlatesAndBolts()
        {
            var records = new List<ConnectionXDataRecord>
            {
                // 同一节点 JD-01 在三维模型中会产生多块实体，应按 ConnectionId 去重
                new ConnectionXDataRecord
                {
                    ConnectionId = "JD-01",
                    ConnectionType = "BeamColumnEndPlateMoment",
                    PlateGrade = "Q355",
                    PlateThicknessMm = 20,
                    PlateWeightKg = 42.5,
                    BoltSpec = "M20x80 10.9S",
                    BoltCount = 12,
                    BoltWeightKg = 3.96
                },
                new ConnectionXDataRecord
                {
                    ConnectionId = "jd-01",
                    ConnectionType = "BeamColumnEndPlateMoment",
                    PlateGrade = "Q355",
                    PlateThicknessMm = 20,
                    PlateWeightKg = 42.5,
                    BoltSpec = "M20x80 10.9S",
                    BoltCount = 12,
                    BoltWeightKg = 3.96
                },
                // 相同材质与板厚的第二个节点 JD-02，应与 JD-01 合并
                new ConnectionXDataRecord
                {
                    ConnectionId = "JD-02",
                    ConnectionType = "BeamColumnEndPlateMoment",
                    PlateGrade = "Q355",
                    PlateThicknessMm = 20,
                    PlateWeightKg = 37.5,
                    BoltSpec = "M20x80 10.9S",
                    BoltCount = 8,
                    BoltWeightKg = 2.64
                },
                // 不同板厚与锚栓类型的柱脚节点 JD-03
                new ConnectionXDataRecord
                {
                    ConnectionId = "JD-03",
                    ConnectionType = "ColumnBasePlate",
                    PlateGrade = "Q235",
                    PlateThicknessMm = 28,
                    PlateWeightKg = 90.0,
                    BoltSpec = "M24x600 AnchorQ355",
                    BoltCount = 4,
                    BoltWeightKg = 14.2
                }
            };

            ConnectionBomSummary summary = ConnectionBomTakeoffAggregator.AggregateFromXDataRecords(records);

            Assert.Equal(3, summary.TotalConnectionCount);
            Assert.Equal(170.0, summary.TotalPlateWeightKg, 2);
            Assert.Equal(20.8, summary.TotalBoltWeightKg, 2);
            Assert.Equal(2, summary.PlateBillItems.Count);
            Assert.Equal(2, summary.BoltBillItems.Count);

            MemberPartBillItem q355Pl20 = summary.PlateBillItems.Single(p => p.Material == "Q355" && p.SectionName == "PL20");
            Assert.Equal("钢板", q355Pl20.ShapeTypeName);
            Assert.Equal(2, q355Pl20.Count);
            Assert.Equal(80.0, q355Pl20.TotalWeightKg, 2);
            Assert.Equal(0.0, q355Pl20.UnitWeightKgPerM, 3);

            MemberPartBillItem hsBolt = summary.BoltBillItems.Single(b => b.SectionName == "M20x80");
            Assert.Equal("高强螺栓", hsBolt.ShapeTypeName);
            Assert.Equal("10.9S", hsBolt.Material);
            Assert.Equal(20, hsBolt.Count);
            Assert.Equal(80.0, hsBolt.SingleLengthMm, 1);
            Assert.Equal(6.6, hsBolt.TotalWeightKg, 2);

            MemberPartBillItem anchorBolt = summary.BoltBillItems.Single(b => b.ShapeTypeName == "地脚螺栓");
            Assert.Equal("Q355", anchorBolt.Material);
            Assert.Equal(4, anchorBolt.Count);
            Assert.Equal(600.0, anchorBolt.SingleLengthMm, 1);

            // 确保节点钢板与螺栓不会误入一维型钢定尺套材优化
            var cuttingRows = CuttingStockOptimizer.Optimize(summary.GetAllBillItems());
            Assert.Empty(cuttingRows);
        }

        [Fact]
        public void AggregateFromPackages_ShouldAggregateRealConnectionCalculationResults()
        {
            var endPlateInput = new ConnectionDesignInput
            {
                ConnectionId = "JD-101",
                ConnectionType = ConnectionType.BeamColumnEndPlateMoment,
                PlateSteelGrade = SteelGrade.Q355,
                PlateThicknessMm = 20,
                BoltGrade = BoltGrade.Grade10_9S,
                BoltDiameterMm = 20
            };

            var basePlateInput = new ConnectionDesignInput
            {
                ConnectionId = "JD-102",
                ConnectionType = ConnectionType.ColumnBasePlate,
                PlateSteelGrade = SteelGrade.Q355,
                PlateThicknessMm = 28,
                AnchorBoltGrade = BoltGrade.AnchorQ355,
                AnchorBoltDiameterMm = 24,
                AnchorBoltCount = 4
            };

            ConnectionCalculationResult calc1 = ConnectionCalculationService.Calculate(endPlateInput);
            ConnectionCalculationResult calc2 = ConnectionCalculationService.Calculate(basePlateInput);

            ConnectionBomSummary summary = ConnectionBomTakeoffAggregator.AggregateFromPackages(
                new List<ConnectionCalculationResult> { calc1, calc2 });

            Assert.Equal(2, summary.TotalConnectionCount);
            Assert.NotEmpty(summary.PlateBillItems);
            Assert.NotEmpty(summary.BoltBillItems);
            Assert.True(summary.TotalPlateWeightKg > 0.0);
            Assert.True(summary.TotalBoltWeightKg > 0.0);

            double expectedPlateKg = Math.Round(
                calc1.PlateParts.Sum(p => p.GrossWeightKg) + calc2.PlateParts.Sum(p => p.GrossWeightKg), 1);
            double expectedBoltKg = Math.Round(
                calc1.BoltBillItems.Sum(b => b.TotalWeightKg) + calc2.BoltBillItems.Sum(b => b.TotalWeightKg), 1);

            Assert.InRange(Math.Abs(summary.TotalPlateWeightKg - expectedPlateKg), 0.0, 0.2);
            Assert.InRange(Math.Abs(summary.TotalBoltWeightKg - expectedBoltKg), 0.0, 0.2);
        }
    }
}
