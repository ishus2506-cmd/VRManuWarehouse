## Research and method references

### Contemporary e-commerce returns and reverse-logistics process

1. **Tilburg University MSc thesis — “Social Sustainability in Reverse Logistics: A Case Study on CEVA Logistics' Bol Return Center” (submitted 9 January 2025).** This recent case study describes manual work in an e-commerce return centre, including returned-product grading for resale, refurbishment or discard, and discusses repetitive-task ergonomic risks in reverse logistics. It supports the choice of a post-2024 manual returns inspection/disposition task. It does not prescribe the exact fixture layout or task times used in this Unity model.  
   https://arno.uvt.nl/show.cgi?fid=190624

2. **Chameleon — “E-commerce returns processing / reverse logistics” process guidance.** Supplementary process reference for receiving, inspection, repackaging, relabelling and routing returned products. It is an industry workflow description, not a peer-reviewed ergonomic exposure study.  
   https://www.chameleoni.com/

3. **SSI SCHÄFER — “Perfect Flow: Systems and Solutions for Error-Free Processes and Efficient Material Flows / Picking and Handling Systems” (company brochure).** Documents manual warehouse picking, wearable ring scanners, Pick-by-Light/Put-to-Light, ergonomic pick stations, and carton handling/repacking. Retained as supporting evidence for scanner and handling equipment, not as the primary returns-task reference.  
   https://www.ssi-schaefer.com/resource/blob/1825780/b620db5c167c4c0dd337c5fc57f3c063/picking-and-handling-brochure-data.pdf

4. **Health and Safety Executive (UK) — “Moving food and drink: Manual handling solutions for the food and drink industries”, Case 20: Loading flat-pack boxes.** A comparison case describing repetitive conveyor loading, stooping/reaching and engineering controls that improve access height. It is not the primary returns scenario.  
   https://system.a1risksolutions.co.uk/uploads/genricdocs/H_S_E__Moving_food_and_drink_Manual_handling_solutions_for_the_food_and_drink_industries.pdf

5. **Health and Safety Authority (Ireland) — Case Study 8: Repetitive Packing Operation.** Describes repeated transfers into boxes/cages and the ergonomic effect of working height and trunk bending. It is a secondary packing reference.  
   https://www.hsa.ie/eng/workplace_health/manual_handling_display_screen_equipment/risk_assessment_videos/case_study_text_version_/case_study_8_repetitive_packing_operation_text_version/

### OCRA and ergonomic method references

6. **INAIL — OCRA Checklist (2017).** Method reference for repetitive upper-limb risk assessment. OCRA considers technical actions/frequency, force, awkward postures, stereotypy, recovery, duration and complementary factors. The project records timestamps and task events as inputs for later analysis; it does not calculate a validated OCRA Checklist score or OCRA Index.  
   https://www.inail.it/content/dam/inail-hub-site/documenti/2015/10/2017_10_20%20Check%20list%20OCRA.pdf

7. **INAIL — Repetitive upper-limb movements and occupational risk.** Background material on repetitive movements and upper-limb exposure. Use the formal OCRA method and site-specific exposure data for assessment.  
   https://www.inail.it/

### XR and safety-sign references

8. **Unity — XR Hands package documentation.** API and setup reference for retrieving tracked hand-joint poses. The project’s Quest hand visual uses joint data only when the XR Hands subsystem reports a tracked hand; controller-only fallback pose is synthetic and is not measured finger kinematics.  
   https://docs.unity3d.com/Packages/com.unity.xr.hands@1.5/manual/index.html

9. **Meta — Unity Passthrough documentation.** Official setup reference for Quest passthrough integration. Passthrough is optional for this fully virtual returns-workcell task.  
   https://developers.meta.com/horizon/documentation/unity/unity-passthrough/

10. **ISO 3864-1:2011 — Graphical symbols: Safety colours and safety signs, Part 1: Design principles.** General shape and colour framework for safety signage.  
    https://www.iso.org/standard/51021.html

11. **ISO 7010:2019 — Graphical symbols: Safety colours and safety signs, Registered safety signs.** Registered safety sign designs. Custom A/B/C disposition plaques and bench route arrows in the Unity scene are process-wayfinding aids, not ISO 7010 safety signs. Check the applicable national adoption and amendments before real operational use.  
    https://www.iso.org/standard/72424.html

## Interpretation and modelling limits

The primary task is a **manual e-commerce returns inspection and disposition operation**: receive a returned item; scan its return ID; manually inspect multiple faces; weigh the item; select restock, refurbishment or quarantine; repack/seal and relabel; and route the item to the matching physical bin. The 2025 Tilburg case study supports manual grading and resale/refurbishment/discard decisions in e-commerce reverse logistics. It does not prove that every return centre uses exactly this sequence, equipment or manual touchpoint.

The Unity scenario deliberately includes multiple upper-limb actions (scanner reach, bilateral grasp, repeated item orientation, scale placement/confirmation, disposition selection, tape handling and label application) rather than modelling only an isolated pick-and-place. The actions and order are an experimental task design informed by the references, not a transcription of a named company’s standard operating procedure.

The **0.65 kg** returned item is a controlled modelling assumption for this experiment. The **5.0 kg** maximum manual handling unit setting is a user-defined scenario constraint, not an OCRA threshold, legal lifting limit or universal safe-load recommendation.

The two CSV outputs preserve cycle timing and discrete event timestamps. They do not provide the complete OCRA input set by themselves. Actual OCRA assessment requires measured/defensible exposure duration, technical-action frequency, force, posture, stereotypy, recovery and relevant complementary factors. Motion capture must be calibrated and synchronized; force/load information and work-rest schedules must be obtained separately. Do not present the raw event log as a calculated OCRA score.

The warehouse dimensions, workcell coordinates, fixture dimensions and item mass are design assumptions, not measured values from CEVA or another named facility. Replace them with site survey and work-study measurements before claiming a facility-specific digital twin or an occupational-risk result.
