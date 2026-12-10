export default function StempelkaartTeller({ totaalSchool, aantalGefilterd, isGefilterd }) {
  return (
    <div className="row g-3 mb-4">
      <div className="col-md-6">
        <div className="card border-primary h-100">
          <div className="card-body">
            <h6 className="text-muted mb-1">Totaal benodigde stempelkaarten (hele school)</h6>
            <h3 className="mb-0 text-primary">{totaalSchool} kaarten</h3>
          </div>
        </div>
      </div>
      <div className="col-md-6">
        <div className="card border-success h-100">
          <div className="card-body">
            <h6 className="text-muted mb-1">
              {isGefilterd ? 'Stempelkaarten voor huidige selectie' : 'Actieve selectie'}
            </h6>
            <h3 className="mb-0 text-success">{aantalGefilterd} kaarten</h3>
          </div>
        </div>
      </div>
    </div>
  );
}