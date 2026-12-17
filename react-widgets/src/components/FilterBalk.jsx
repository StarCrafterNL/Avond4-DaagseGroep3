export default function FilterBalk({
  zoekterm,
  geselecteerdeGroep,
  geselecteerdeAfstand,
  geselecteerdEvenement,
  beschikbareGroepen,
  beschikbareAfstanden,
  beschikbareEvenementen,
  onZoekChange,
  onGroepChange,
  onAfstandChange,
  onEvenementChange,
  onReset
}) {
  return (
    <div className="card mb-3 bg-light">
      <div className="card-body">
        <div className="row g-2 align-items-end">

          <div className="col-md-3">
            <label htmlFor="evenementFilter" className="form-label mb-1">
              Filter op evenement
            </label>
            <select
              id="evenementFilter"
              className="form-select"
              value={geselecteerdEvenement}
              onChange={(e) => onEvenementChange(e.target.value)}
            >
              <option value="">Alle evenementen</option>
              {beschikbareEvenementen.map((evenement) => (
                <option key={evenement.id} value={String(evenement.id)}>
                  {evenement.naam}
                </option>
              ))}
            </select>
          </div>

          <div className="col-md-3">
            <label className="form-label mb-1">Zoek op leerlingnaam</label>
            <input
              type="text"
              className="form-control"
              placeholder="Typ een naam..."
              value={zoekterm}
              onChange={(e) => onZoekChange(e.target.value)}
            />
          </div>

          <div className="col-md-2">
            <label className="form-label mb-1">Filter op groep / klas</label>
            <select
              className="form-select"
              value={geselecteerdeGroep}
              onChange={(e) => onGroepChange(e.target.value)}
            >
              <option value="">Alle groepen</option>
              {beschikbareGroepen.map((groep) => (
                <option key={groep} value={groep}>{groep}</option>
              ))}
            </select>
          </div>

          <div className="col-md-2">
            <label className="form-label mb-1">Filter op afstand</label>
            <select
              className="form-select"
              value={geselecteerdeAfstand}
              onChange={(e) => onAfstandChange(e.target.value)}
            >
              <option value="">Alle afstanden</option>
              {beschikbareAfstanden.map((km) => (
                <option key={km} value={String(km)}>{km} km</option>
              ))}
            </select>
          </div>

          <div className="col-md-2">
            <button
              type="button"
              className="btn btn-outline-secondary w-100"
              onClick={onReset}
            >
              Filters wissen
            </button>
          </div>

        </div>
      </div>
    </div>
  );
}