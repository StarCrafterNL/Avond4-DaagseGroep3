import { useEffect, useState } from 'react';
import StempelkaartTeller from './StempelkaartTeller';
import FilterBalk from './FilterBalk';
import LeerlingenTabel from './LeerlingenTabel';

export default function SchoolDashboard({ schoolNaam }) {
  const [inschrijvingen, setInschrijvingen] = useState([]);
  const [zoekterm, setZoekterm] = useState('');
  const [geselecteerdeGroep, setGeselecteerdeGroep] = useState('');
  const [geselecteerdeAfstand, setGeselecteerdeAfstand] = useState('');
  const [laden, setLaden] = useState(true);
  const [foutmelding, setFoutmelding] = useState('');

  useEffect(() => {
    fetch('/api/school/inschrijvingen', { credentials: 'same-origin' })
      .then((res) => {
        if (!res.ok) throw new Error('Kan inschrijvingen niet ophalen (geen toegang).');
        return res.json();
      })
      .then((data) => {
        setInschrijvingen(data);
        setLaden(false);
      })
      .catch((err) => {
        setFoutmelding(err.message);
        setLaden(false);
      });
  }, []);

  // Derived state tijdens render (geen dubbele useState)
  const beschikbareGroepen = [...new Set(inschrijvingen.map((i) => i.groep).filter(Boolean))].sort();
  const beschikbareAfstanden = [...new Set(inschrijvingen.map((i) => i.afstandKm).filter((km) => km > 0))].sort((a, b) => a - b);

  const gefilterdeLeerlingen = inschrijvingen.filter((item) => {
    const matchNaam = (item.leerlingNaam || '').toLowerCase().includes(zoekterm.toLowerCase());
    const matchGroep = !geselecteerdeGroep || item.groep === geselecteerdeGroep;
    const matchAfstand = !geselecteerdeAfstand || String(item.afstandKm) === geselecteerdeAfstand;
    return matchNaam && matchGroep && matchAfstand;
  });

  const isGefilterd = Boolean(zoekterm || geselecteerdeGroep || geselecteerdeAfstand);

  function handleReset() {
    setZoekterm('');
    setGeselecteerdeGroep('');
    setGeselecteerdeAfstand('');
  }

  async function handleVerwijder(id, naam) {
    if (!window.confirm(`Weet je zeker dat je ${naam} wilt uitschrijven?`)) return;

    const res = await fetch(`/api/school/inschrijvingen/${id}`, {
      method: 'DELETE',
      credentials: 'same-origin'
    });

    if (res.ok) {
      setInschrijvingen((vorige) => vorige.filter((item) => item.id !== id));
    } else {
      alert('Verwijderen mislukt.');
    }
  }

  if (laden) return <p className="text-muted">Leerlingenoverzicht laden...</p>;
  if (foutmelding) return <div className="alert alert-danger">{foutmelding}</div>;

  return (
    <div className="mt-4">
      <h4>Ingeschreven leerlingen van {schoolNaam}</h4>
      <StempelkaartTeller
        totaalSchool={inschrijvingen.length}
        aantalGefilterd={gefilterdeLeerlingen.length}
        isGefilterd={isGefilterd}
      />
      <FilterBalk
        zoekterm={zoekterm}
        geselecteerdeGroep={geselecteerdeGroep}
        geselecteerdeAfstand={geselecteerdeAfstand}
        beschikbareGroepen={beschikbareGroepen}
        beschikbareAfstanden={beschikbareAfstanden}
        onZoekChange={setZoekterm}
        onGroepChange={setGeselecteerdeGroep}
        onAfstandChange={setGeselecteerdeAfstand}
        onReset={handleReset}
      />
      <LeerlingenTabel
        leerlingen={gefilterdeLeerlingen}
        onVerwijder={handleVerwijder}
      />
    </div>
  );
}