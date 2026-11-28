## Research and method references

### Real warehouse and goods-to-person process references

1. **TU Darmstadt, Institute of Ergonomics and Human Factors (IAD) — “Design of order picking stations according to ergonomic criteria”.** The study states that goods-to-person systems may deliver items to a station automatically, while the actual picking remains manual. It examines work height, reach distance and reach angle, and records posture and movement with motion capture during order-picking trials. This supports a task where the item transport is automated but the worker still performs repeated pick/place actions that must be assessed. It does not provide dimensions for this Unity warehouse.  
   https://www.iad.tu-darmstadt.de/forschung_iad/forschungsgruppen_iad/abg_iad/gestaltung_von_arbeitsplaetzen_iad/gestaltung_von_kommissionierstationen_iad/gestaltung_von_kommissionierstationen_iad.en.jsp

2. **SSI SCHÄFER — “Perfect Flow: Systems and Solutions for Error-Free Processes and Efficient Material Flows / Picking and Handling Systems” (company brochure).** The brochure documents manual picking with RF terminals connected to wearable ring scanners; Pick-by-Light compartment indicators; Put-to-Light order-bin placement; ergonomic and advanced pick stations; orders picked directly into order bins/cartons; and United Drug workstations using pallet-lifting tables for carton repacking with automatic empty-carton removal. It also describes a fully automatic A-Frame for small/fast-moving product units. These are examples of industrial practices, not proof that every facility uses the same process.  
   https://www.ssi-schaefer.com/resource/blob/1825780/b620db5c167c4c0dd337c5fc57f3c063/picking-and-handling-brochure-data.pdf

3. **Modula World — “Inside Marposs: Near-Zero Picking Errors with Modula” (14 Nov 2023).** Real Marposs facility in Bentivoglio, Italy; the video description identifies Modula vertical lift modules, conveyor systems, Put-to-Light sorting, picking, checking, packing and shipping. Used as a visual/process reference for industrial intralogistics, not as a source of unreported dimensions or weights.  
   https://www.youtube.com/watch?v=JSVRiT5Lv28

4. **Health and Safety Executive (UK) — “Moving food and drink: Manual handling solutions for the food and drink industries”, Case 20: Loading flat-pack boxes.** Documents repetitive loading of flat-pack boxes onto a conveyor, including stooping/reaching and the use of lifting equipment to bring loads to a suitable height. This remains relevant as a contrasting handling scenario rather than the primary task in the goods-to-person study.  
   https://system.a1risksolutions.co.uk/uploads/genricdocs/H_S_E__Moving_food_and_drink_Manual_handling_solutions_for_the_food_and_drink_industries.pdf

5. **Health and Safety Authority (Ireland) — Case Study 8: Repetitive Packing Operation.** Describes repeated part-to-box and box-to-cage transfers, identifies unstable posture/excessive lowering/repetitive trunk bending, and demonstrates raising the cage to improve access height.  
   https://www.hsa.ie/eng/workplace_health/manual_handling_display_screen_equipment/risk_assessment_videos/case_study_text_version_/case_study_8_repetitive_packing_operation_text_version/

### OCRA and technical integration references

6. **INAIL — OCRA Checklist (2017).** Method reference for repetitive upper-limb risk assessment. OCRA considers factors including technical actions/frequency, force, awkward postures, stereotypy, recovery, duration and complementary factors. The project records events and motion data as inputs for later assessment; it is not a validated OCRA implementation and does not infer an OCRA score from the item mass alone. The 5.0 kg maximum is a user-defined study constraint, not an OCRA pass/fail threshold.  
   https://www.inail.it/content/dam/inail-hub-site/documenti/2015/10/2017_10_20%20Check%20list%20OCRA.pdf

7. **Meta — Unity Passthrough documentation.** Official setup reference for Quest passthrough integration.  
   https://developers.meta.com/horizon/documentation/unity/unity-passthrough/

8. **ISO 3864-1:2011 — Graphical symbols: Safety colours and safety signs, Part 1: Design principles.** Defines the general geometric shape and colour framework for safety signs; ISO's catalogue lists the 2011 edition as confirmed in 2022.  
   https://www.iso.org/standard/51021.html

9. **ISO 7010:2019 — Graphical symbols: Safety colours and safety signs, Registered safety signs.** Defines the registered safety-sign designs, with shape and colour linked to ISO 3864-1 and symbol design linked to ISO 3864-3. Use the registered artwork for real safety signs; the custom Unity process-flow pictograms are wayfinding aids, not ISO 7010 signs. Check the applicable current national edition/amendments before any operational deployment.  
   https://www.iso.org/standard/72424.html

10. **Unity — XR Plug-in Management / OpenXR documentation.** Official reference for configuring XR providers and Android/Quest builds.  
   https://docs.unity3d.com/Packages/com.unity.xr.management@4.5/manual/index.html  
   https://docs.unity3d.com/Packages/com.unity.xr.openxr@1.14/manual/index.html

## Interpretation used in the project

The task is modelled as **goods-to-person picking with a 0.5 kg SKU**, source tote, operator pick, simulated wearable ring-scan confirmation, and order-tote placement. The user-defined hard ceiling is 5.0 kg for any manual handling unit. The real-source references establish that manual picking/scanning/placement and repetitive upper-limb activity still occur in automated or semi-automated warehouse systems; they do not establish the 0.5 kg test mass or the 5.0 kg study ceiling.

The scene dimensions and equipment positions are engineering assumptions. None of the cited videos, brochures or method documents supplies a measured plan of the exact facility represented in this Unity scene.
