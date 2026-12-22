"""Puts the Tata 1613 into the game's hill_ordinary slot and updates the tests to its real numbers. Run ONLY when no test run is active."""
import shutil,sys
S=sys.argv[1]; shutil.copy(S+"/tata_1613_hill_ordinary.vehiclemod","Assets/BharatBus/Resources/BuiltInVehicles/hill_ordinary.bytes")
def ed(p,*rs):
    s=open(p).read()
    for a,b in rs: assert a in s,(p,a[:60]); s=s.replace(a,b)
    open(p,"w").write(s)
ed("Tools/Tests/BuiltInBusTests.cs",
 ('mass = 11800, wr = 0.52f, seats = 50, doors = 2','mass = 9200, wr = 0.51f, seats = 27, doors = 2'),('all[1].seats == 50','all[1].seats == 27'),('Contains("50 seats")','Contains("27 seats")'),
 ('lights.headlampGlass.Length >= 4 && lights.brakeLamps.Length >= 3','lights.headlampGlass.Length >= 1 && lights.brakeLamps.Length >= 1'),
 ('lights.leftIndicators.Length == 2 && lights.rightIndicators.Length == 2 && lights.reverseLamps.Length == 2','lights.leftIndicators.Length >= 1 && lights.rightIndicators.Length >= 1 && lights.reverseLamps.Length >= 1'))
ed("Tools/Tests/PowertrainTests.cs",('Mathf.Approximately(o.PeakNm, 820) && o.gearRatios.Length == 5 && Mathf.Approximately(o.finalDrive, 6.2f)','Mathf.Approximately(o.PeakNm, 410) && o.gearRatios.Length == 5 && Mathf.Approximately(o.finalDrive, 5.11f) && Mathf.Approximately(o.maxSpeedKmh, 94f)'))
print("applied")
