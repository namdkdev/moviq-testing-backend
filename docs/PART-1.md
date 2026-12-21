# Part 1 - Written questions

## 1. Khi yêu cầu dự án không rõ ràng, bạn đã xử lý như thế nào?

- Trong quá trình tham gia các dự án thực tế, tôi từng gặp những trường hợp BA và PM không có đủ thời gian để hoàn thiện tài liệu nghiệp vụ và FS cho các phân hệ mà tôi đảm nhận. Thay vì triển khai dựa theo những suy nghĩ của tôi thì tôi chủ động trao tìm và gặp trực tiếp BA để trao đổi làm rõ yêu cầu, quy trình nghiệp vụ và các thắc mắc về cách vận hành của từng màn hình. Sau khi thống nhất được cách thức hoạt động của từng chức năng thì tôi mới tiến hành thiết kế luồng xử lý và triển khai xây dựng hệ thống. Cách tiếp cận này giúp tôi hạn chế việc hiểu sai nghiệp vụ, giảm thời gian chỉnh sửa và đảm bảo sau khi hoàn tất build sẽ có kết quả đáp ứng đúng với nhu cầu thực tế.

## 2. Khi AI sinh ra code sai hoặc có rủi ro, bạn phát hiện và xử lý như thế nào?

- Trước khi đưa cho AI xây dựng, lúc nào tôi cũng chuẩn bị 1 file md được mô tả chi tiết nghiệp vụ, luồng xử lý, case ràng buộc và case có thể lỗi cho từng màn hình, từng chức năng trong màn hình đó. Việc cung cấp đầy đủ tài liệu và ngữ cảnh giúp cho việc AI sinh code trở nên tốt hơn giảm thiểu sai sót khi sinh code rất nhiều. Sau khi code được AI sinh tôi luôn đối chiếu kết quả thực tế, luồng xử lý có đúng với nghiệp vụ hay không.
- Trong trường hợp có phần nào xử lý sai hoặc chưa đúng với yêu cầu nghiệp vụ, tôi sẽ tìm ra nguyên nhân vì sao lỗi và đưa cho AI ngữ cảnh và nghiệp vụ đúng để sửa lại. Với các lỗi nhỏ thì tôi trực tiếp xử lý để tiết kiệm thời gian lẫn token.

## 3. Bạn từng hoàn thành sản phẩm thực tế nhanh nhất trong bao lâu? Bạn đã lược bỏ những gì để kịp tiến độ?

- Tôi từng hoàn thành và đưa dự án ERP mảng salon vào vận hành thực tế trong 2 tháng. Tôi đảm nhận trực tiếp toàn bộ quy trình phát triển từ Backend, Frontend đến DevOps và triển khai môi trường Production.
- Trong giai đoạn đầu, tôi đã xây dựng trước giao diện với html (sử dụng ChatGPT để generate nhanh) tạo ra giao diện thực tế để cho nhân viên trực tiếp trải nghiệm thao tác trên website và đưa ra các phản hồi trước khi xây dựng chính thức với framework. Việc này giúp tôi xác định được nhu cầu thực tế, tối ưu trải nghiệm để vận hành tốt nhất mà không bị tăng vấn đề cho cửa hàng.
- Để đảm bảo được tiến độ thì tôi ưu tiên đưa các chức năng nghiệp vụ được sử dụng trong quá trình vận hành hằng ngày và dời các chức năng ít cấp thiết hơn như là báo cáo, một số tiện ích dành cho nhân viên sang giai đoạn tiếp theo sau khi đã có được phản hồi tốt về các chức năng cốt lõi.

## 4. Làm thế nào để đảm bảo chất lượng code khi sử dụng AI để lập trình nhanh?

- Trước khi để AI tạo code thì tôi xác định lại các yêu cầu, ranh giới kiến trúc và tiêu chí chấp nhận, sau đó tôi sử dụng AI để tăng tốc cho các task nhỏ và cần sự tập trung. Những chức năng được sinh code tôi luôn đảm bảo các tiêu chí bảo mật, chính xác với nghiệp vụ logic kinh doanh, khả năng bảo trì và tính mở rộng. Khi không chắc chắn thì tôi sẽ làm rõ và tìm hiểu tài liệu chính thống để xác định đúng mới cho phép sinh code.


## Professional links

- GitHub: [namdkdev](https://github.com/namdkdev).
- This assessment, backend: [moviq-testing-backend](https://github.com/namdkdev/moviq-testing-backend).
- This assessment, frontend: [moviq-testing-frontend](https://github.com/namdkdev/moviq-testing-frontend).

The four answers above retain the candidate's supplied wording. The salon ERP project and the candidate's end-to-end role are described in answer 3.
