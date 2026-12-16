# SPUAS2 — Technical References and Engineering Bibliography

**Revision:** 1.0 · 16 December 2026
**Status:** Working reference for product development, civilian simulation and engineering validation, MVP reviews, and final product documentation.
**Repository:** [veerendra-saraswathi/spuas2](https://github.com/veerendra-saraswathi/spuas2)
**Recommended repository location:** `docs/research/TECHNICAL_REFERENCES.md`

## 1. Purpose and citation policy

Use this living bibliography to guide developer education, evaluate technology decisions, substantiate technical descriptions in client presentations, and document the quality and limitations of the product. It can also inform the general software-engineering and data-governance work in Samanvaya.

Distinguish these four citation relationships:

- **Component used:** an external library or technology is present in the software.
- **Background literature:** a publication explains a related concept; this does not establish that its algorithm was implemented.
- **Engineering reference:** a standard, handbook or publication guides future evaluation; this does not constitute compliance or certification.
- **Internal evidence:** a repository revision, test result, dataset record or demonstrable artifact establishes a specific project claim.

Do not infer authorship, prior use of a publication, certification, product maturity or field performance from the references alone. The bibliography is a retrospective mapping of relevant literature and a prospective reading plan, not a record that every item was consulted during implementation.

## 2. Developer bookshelf

| ID | Book | Main study objective | Priority |
|---|---|---|---|
| B01 | Joseph Albahari, *C# 12 in a Nutshell*, O'Reilly, 2023. [Publisher](https://www.oreilly.com/library/view/c-12-in/9781098147433/) | C# fundamentals, collections, objects, exceptions and concurrency | Essential |
| B02 | Joseph Hocking, *Unity in Action*, 3rd ed., Manning. [Publisher](https://www.manning.com/books/unity-in-action-third-edition) | Unity application structure, scenes and scripting | Essential |
| B03 | Jon Skeet, *C# in Depth*, 4th ed., Manning. [Publisher](https://www.manning.com/books/c-sharp-in-depth-fourth-edition) | Advanced language understanding and maintainable C# | High |
| B04 | Tomas Akenine-Möller, Eric Haines, Naty Hoffman et al., *Real-Time Rendering*, 4th ed., 2018. [Publisher](https://www.routledge.com/Real-Time-Rendering-Fourth-Edition/AkenineMoller-Haines-Hoffman/p/book/9781138627000) | Concepts of the graphics pipeline, rasterization and interactive 3D visualization | Essential |
| B05 | Titus Winters, Tom Manshreck and Hyrum Wright, *Software Engineering at Google*, O'Reilly, 2020. [Reference](https://research.google/pubs/software-engineering-at-google/) | Sustainable code, testing, code review and team engineering practices | High |
| B06 | Brendan Gregg, *Systems Performance*, 2nd ed., Addison-Wesley. [Author resources](https://www.brendangregg.com/systems-performance-2nd-edition-book.html) | General software measurement, CPU and memory observation, benchmarking methodology | High |
| B07 | Martin Kleppmann and Chris Riccomini, *Designing Data-Intensive Applications*, 2nd ed., O'Reilly, 2026. [Publisher](https://www.oreilly.com/library/view/designing-data-intensive/9781098119058/) | Reliability, data systems and enterprise architecture principles | High |
| B08 | NASA, *Systems Engineering Handbook*, NASA/SP-2016-6105 Rev. 2. [Official handbook](https://www.nasa.gov/reference/systems-engineering-handbook/) | Requirements, technical management, product realization and validation | Essential |

**Version note:** C# books are broader than the APIs and language features supported by an individual Unity version. Use the Unity 6.7 manual and project settings as the authoritative implementation reference.

## 3. Research literature

| ID | Full reference | Relationship to SPUAS2 |
|---|---|---|
| R01 | J. S. Berndt, “JSBSim: An Open Source Flight Dynamics Model in C++,” AIAA Modeling and Simulation Technologies Conference, AIAA 2004-4923, 2004. [Paper](https://jsbsim.sourceforge.net/JSBSimAnOpenSourceFlightDynamicsModelinCPP.pdf) | Component documentation for the existing simulation library; not a claim of independent model validation. |
| R02 | H. Hoppe, “Progressive Meshes,” *Proceedings of ACM SIGGRAPH*, pp. 99–108, 1996. DOI: 10.1145/237170.237216. [Author page](https://hhoppe.com/proj/pm/) | Related computer-graphics literature on multi-resolution geometry. No claim of exact algorithm implementation. |
| R03 | H. Hoppe, “Smooth View-Dependent Level-of-Detail Control and its Application to Terrain Rendering,” 1998. [Microsoft Research](https://www.microsoft.com/en-us/research/publication/smooth-view-dependent-level-of-detail-control-and-its-application-to-terrain-rendering/) | Background literature for general 3D terrain visualization. No claim of exact algorithm implementation. |
| R04 | G. K. Sandve et al., “Ten Simple Rules for Reproducible Computational Research,” *PLOS Computational Biology*, 2013. DOI: 10.1371/journal.pcbi.1003285. [Open access article](https://journals.plos.org/ploscompbiol/article?id=10.1371/journal.pcbi.1003285) | General experiment reproducibility, software versions, records and evidence preservation. |

## 4. Official documentation and public resources

| ID | Reference | Use in product development |
|---|---|---|
| R05 | Microsoft, [C# language documentation](https://learn.microsoft.com/en-us/dotnet/csharp/) | C# APIs and language fundamentals. |
| R06 | Unity, [Unity 6.7 User Manual](https://docs.unity.com/en-us/engine/6000.7/manual) | Version-matched development guidance, scenes, graphics and editor workflows. |
| R07 | Unity Learn, [Junior Programmer pathway](https://learn.unity.com/pathway/junior-programmer) | Structured developer training, debugging and version control. |
| R08 | JSBSim Project, [Reference documentation](https://jsbsim.sourceforge.net/documentation.html) | Identify and document the third-party library used. Match its documentation to the pinned software version. |
| R09 | GDAL, [Raster Data Model](https://gdal.org/en/stable/user/raster_data_model.html) | Interpretation of raster metadata and georeferencing conventions. |
| R10 | Open Geospatial Consortium, [GeoTIFF Standard](https://www.ogc.org/standards/geotiff/) | Geospatial data format reference. |
| R11 | Copernicus Data Space Ecosystem, [Copernicus DEM](https://dataspace.copernicus.eu/explore-data/data-collections/copernicus-contributing-missions/collections-description/COP-DEM) | Dataset characteristics, release documentation and access conditions. |
| R12 | Unity, [Profiler documentation](https://docs.unity.com/en-us/engine/6000.0/manual/analysis/profiler) | General application profiling reference; consult the equivalent 6.7 documentation where available. |
| R13 | W3C, [PROV Overview](https://www.w3.org/TR/prov-overview/), 2013. | General provenance concepts for engineering session records and evidence links. |

**Dataset caveat:** Copernicus DEM is a digital surface model (DSM), which may include vegetation, buildings and infrastructure. Do not describe the Luxembourg dataset as a validated bare-earth terrain model. Record its source, release, transformations, metadata and applicable redistribution terms before publishing the dataset. Until provenance is confirmed, keep the local dataset and Unity metadata outside the tracked repository.

## 5. Standards and handbooks

| ID | Reference | Review purpose |
|---|---|---|
| R14 | NASA, [NASA-STD-7009B, Standard for Models and Simulations](https://standards.nasa.gov/standard/nasa/nasa-std-7009) | Model credibility, documented assumptions and evidence-based acceptance. |
| R15 | NASA, [NASA-HDBK-7009, Handbook for Models and Simulations](https://standards.nasa.gov/standard/NASA/NASA-HDBK-7009) | Guidance for evaluating simulation practices. |
| R16 | NASA, [NASA/SP-2016-6105 Rev. 2, Systems Engineering Handbook](https://ntrs.nasa.gov/citations/20170001761) | Requirements, design processes, technical management, product realization, verification and validation. |
| R17 | ISO/IEC, [25010:2023, Product quality model](https://www.iso.org/standard/78176.html) | Software quality attributes and an evaluation framework. |
| R18 | W3C, [PROV family of documents](https://www.w3.org/TR/prov-overview/) | Interoperable provenance vocabulary and data lineage concepts. |

These are recommended reference frameworks, not a statement that the product has been independently assessed or certified against them.

## 6. Technology-to-reference mapping

| Product component | References | Current relationship |
|---|---|---|
| C# application | B01, B03, R05 | Language and general development reference |
| Unity application | B02, R06, R07 | Version-specific application framework and training |
| Interactive rendering | B04, R02, R03 | General computer-graphics background |
| Existing simulation dependency | R01, R08 | Third-party component foundation |
| Geospatial data handling | R09, R10, R11 | Data format and dataset references |
| Performance reporting | B06, R12 | General software benchmark methodology |
| Session and evidence registry | R04, R13, R18 | Reproducibility and provenance concepts |
| General software and product quality | B05, R16, R17 | Development and evaluation guidance |
| Broader enterprise data architecture | B07 | General data architecture reference |
| Simulation credibility | R14, R15 | Reference for evidence and limitations |

## 7. Internal engineering evidence index

External references explain concepts and components. Internal evidence is necessary to substantiate project-specific claims.

| ID | Internal source | What it establishes / limitation |
|---|---|---|
| E01 | [SPUAS2 repository](https://github.com/veerendra-saraswathi/spuas2) | Repository location and recorded source history. |
| E02 | [feat/unity-physics-fleet branch](https://github.com/veerendra-saraswathi/spuas2/tree/feat/unity-physics-fleet) | Development work reported as pushed; review the exact revision when citing. |
| E03 | `results/unity/p4g-p4i-validation-2026-12-16.txt` | Historical application-reported validation results; not a new run of the portable checkout. |
| E04 | `results/unity/benchmark-summary.csv` | Structured rendering benchmark summary derived from E03. |
| E05 | `tools/unity_benchmark.py` and `tools/unity_dashboard.py` | Reporting and visualization source code. |
| E06 | `tools/resource_monitor.py`, `tools/resource_summary.py` | Generic process-level software monitoring and recorded-session analysis. |
| E07 | `tools/session_manifest.py`, `tools/verify_session.py`, `tools/session_index.py` | Session manifests, relative file-integrity checks and registry. These are not digitally signed records. |
| E08 | `tools/benchmark_compare.py` | Comparison logic. The self-comparison was a smoke test, not a second independent run. |
| E09 | `tests/` | Automated test suite. Last explicitly reported full count: 22 passing tests; a subsequent dashboard integration test was added. Obtain the latest test output before citing an updated count. |
| E10 | Unity compilation log | Portable project compiled with exit status zero; full runtime regression of that checkout is still unconfirmed. |
| E11 | Client Statement of Work and acceptance matrix | To be included in the controlled client review pack; reference exact revision and applicable requirements. |

## 8. Presentation citation plan

### MVP review

| Slide topic | Citation footer / evidence |
|---|---|
| Problem and scope | Client-approved requirements [E11] |
| Architecture and technology inventory | [R05, R06, R08]; corresponding repository revision [E02] |
| 3D visualization and geographic data | [B04, R09, R10, R11] |
| Simulation component overview | [R01, R08] |
| Product demonstration | [E02] and actual recording identifier |
| Recorded benchmark results | [E03, E04]; hardware and software configuration, workload, measurement method, and date |
| Software resource dashboard | [E05, E06]; label data as recorded or current |
| Evidence management | [R04, R13, E07] |
| Testing and product gaps | [R14, R16, R17, E09, E10] |
| References | Full numbered bibliography, with authors, titles, year/version and links |

### Final product review

In addition to the MVP references, include the controlled requirement-to-test matrix, acceptance thresholds and results, reproducible run identifiers, deployment instructions, known limitations, third-party license inventory, data lineage, and any independent evaluation evidence actually available.

### Example caption

> Technical background: GDAL Raster Data Model [R09]; OGC GeoTIFF Standard [R10]. Implementation evidence: SPUAS2 repository, exact commit and dataset-manifest ID [E01–E02].

For an experimental result, cite the evidence file and configuration directly. Avoid claims of performance equivalence, accuracy, certification or readiness that are not demonstrated by the acceptance evidence.

## 9. Ten-week developer reading plan

| Week | Reading | Product-development objective |
|---:|---|---|
| 1 | B01 and R05 | C# fundamentals |
| 2 | B02 and R06 | Unity development and editor workflows |
| 3 | B04 | Graphics fundamentals |
| 4 | R08–R11 | Document third-party libraries and data formats |
| 5 | B06 and R12 | Understand application profiling and measurement |
| 6 | B08 and R16 | System engineering and requirements |
| 7 | R14–R15 | Evaluate model credibility and evidence limitations |
| 8 | B07 | General enterprise software and data architecture |
| 9 | B05 and R17 | Testing, maintainability and product quality |
| 10 | R04, R13, R18 | Reproducibility, session management and provenance |

## 10. Maintenance and review

- Keep reference IDs stable across Git revisions and presentations.
- When adding a publication, record its author, title, publication year, DOI or URL, relevance, and whether it is implemented, background or guidance.
- Link exact code revisions and documented datasets to client-facing claims.
- Maintain a third-party component and dataset license inventory.
- Recheck version-sensitive documentation and dataset terms before client delivery.
- Preserve old validation records; distinguish them from new runtime results.
- Update this bibliography with actual design decisions, rather than attributing earlier implementation to newly discovered sources.

**Recommended companion document:** a Technical Black Book covering architecture decisions, implementation history, quality evaluation and traceable evidence. This bibliography is its reference foundation, not the complete Black Book.
